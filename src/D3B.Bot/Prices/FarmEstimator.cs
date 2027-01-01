using System.Collections.Frozen;
using System.Text.RegularExpressions;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Movement;
using D3B.Data;
using D3B.Data.Dungeons;
using D3B.Data.Maps;
using D3B.Data.Monsters;
using D3B.Data.World;
using D3B.Engine.Criteria;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;

namespace D3B.Bot.Prices;

/// <summary>Reckons what fighting in each sub-area should bring a character: what the monsters drop at the average prices, over the time its spells need to beat them (D655).</summary>
public sealed partial class FarmEstimator
{
    /// <summary>The chance of a drop, in percent, under which it is left out: a rare one's price is seldom paid, and an hour seldom sees it.</summary>
    public const double LeastChance = 3;

    /// <summary>How long a turn lasts, the group's included.</summary>
    public static readonly TimeSpan Turn = TimeSpan.FromSeconds(13);

    /// <summary>How long goes by between two fights.</summary>
    public static readonly TimeSpan Between = TimeSpan.FromSeconds(11);

    // The odds know the spells of a boss, not the riddle that makes it vulnerable: only the dungeons well under the character are reckoned.
    private const int Ease = 20;
    private const int HighestLevel = 200;

    // Measured on 3.8.4.9: open for a few weeks a year. Nowel's island, Vulkania, Pwâk's island, and Halouine's vegetable patch and pumpkin field.
    private static readonly FrozenSet<int> _seasonalAreas = [42, 50, 71];
    private static readonly FrozenSet<int> _seasonalSubAreas = [784, 1017];

    // Listed in sub-areas open all year, but met at Halouine only: its gobball and its tofu; at Pwâk's only: the chocolate gobball; and the chests, one in a whole forest.
    private static readonly FrozenSet<int> _seldomMet = [649, 793, 794, 1078, 1232];

    private readonly GameWorld _world;
    private readonly GameTables _tables;
    private readonly GameMaps _maps;
    private readonly Lazy<Dictionary<int, int>> _homes;

    /// <summary>Gets how many maps a sub-area must show: fewer leave nobody to fight after a few fights.</summary>
    public int LeastMaps { get; init; } = 5;

    /// <summary>Initializes a new instance of the <see cref="FarmEstimator"/> class.</summary>
    /// <param name="world">The world: the sub-areas and their monsters.</param>
    /// <param name="tables">The pack's tables: the monsters, their drops, the spells.</param>
    /// <param name="maps">The maps, one of each sub-area being where its fight is imagined.</param>
    public FarmEstimator(GameWorld world, GameTables tables, GameMaps maps)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(maps);

        _world = world;
        _tables = tables;
        _maps = maps;
        _homes = new Lazy<Dictionary<int, int>>(HomesOfMonsters);
    }

    [GeneratedRegex("[A-Za-z]{2}(?=[=!<>~])")]
    private static partial Regex Asked();

    private static bool IsSeasonal(in SubArea subArea)
    {
        return _seasonalAreas.Contains(subArea.AreaId) || _seasonalSubAreas.Contains(subArea.Id);
    }

    private static TimeSpan TimeOf(FightOdds odds)
    {
        return (Turn * Math.Max(1, odds.TurnsToWin)) + Between;
    }

    private static Dictionary<int, double> CountsOf(Dictionary<int, double> worth, FrozenDictionary<int, long> prices)
    {
        return worth.Where(pair => pair.Value > 0).ToDictionary(pair => pair.Key, pair => pair.Value / prices[pair.Key]);
    }

    private static IReadOnlyList<(int ItemId, double Worth)> BestOf(Dictionary<int, double> worth)
    {
        return [.. worth.OrderByDescending(pair => pair.Value).Take(3).Select(pair => (pair.Key, pair.Value))];
    }

    /// <summary>Ranks the sub-areas and the dungeons a character may fight in, the most kamas an hour first.</summary>
    /// <param name="state">The character.</param>
    /// <param name="prices">The average prices, by item.</param>
    /// <param name="now">The moment, which says whether the account is subscribed.</param>
    /// <param name="cancellationToken">Stops the reckoning.</param>
    /// <returns>The sub-areas and the dungeons whose monsters drop something worth kamas and that the character should beat; none for a character whose characteristics are not known.</returns>
    public IReadOnlyList<FarmEstimate> Rank(CharacterState state, FrozenDictionary<int, long> prices, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(prices);

        var level = state.Level ?? 0;
        var subscribed = state.IsSubscribedAt(now);
        var facts = WorldTravel.FactsOf(state, now) with { MapId = null, Cell = null };
        var well = state with { Life = state.MaxLife };
        var dungeons = _tables.Dungeons.SubAreas.ToArray().ToHashSet();
        var shown = _world.Atlas.Positions.ToArray().Where(position => position.WorldMap >= 0 && _world.Graph.Contains(position.MapId)).ToLookup(position => position.SubAreaId, position => position.MapId);
        var estimates = new List<FarmEstimate>();
        var tactics = new FightTactics(_tables);

        foreach (var subArea in _world.Atlas.SubAreas.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (subArea.Level > level || (!subscribed && !subArea.BasicAccountAllowed) || dungeons.Contains(subArea.Id) || shown[subArea.Id].Count() < LeastMaps)
                continue;

            if (Of(well, prices, facts with { SubAreaId = subArea.Id, AreaId = subArea.AreaId }, [.. _world.Atlas.MonstersOf(subArea)], shown[subArea.Id], tactics) is { } estimate)
                estimates.Add(estimate with { IsSeasonal = IsSeasonal(subArea) });
        }

        foreach (var dungeon in _tables.Dungeons.Dungeons.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (dungeon.OptimalLevel > Math.Min(level, HighestLevel) - Ease || _tables.Dungeons.SubAreasOf(dungeon) is not { Length: > 0 } held || !_world.Atlas.TryGetSubArea(held[0], out var subArea) || (!subscribed && !subArea.BasicAccountAllowed))
                continue;

            int[] listed = [.. held.ToArray().SelectMany(id => _world.Atlas.TryGetSubArea(id, out var part) ? _world.Atlas.MonstersOf(part).ToArray() : [])];

            if (Of(well, prices, facts with { SubAreaId = subArea.Id, AreaId = subArea.AreaId }, dungeon, listed, tactics) is { PerFight: > 0 } estimate)
                estimates.Add(estimate with { IsSeasonal = IsSeasonal(subArea) });
        }

        return [.. estimates.OrderByDescending(estimate => estimate.PerHour)];
    }

    /// <summary>Finds the monster of the open world most likely to drop an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The monster, a sub-area it lives in and its chance, in percent; <see langword="null"/> for an item none drops, or hardly ever.</returns>
    public (int MonsterId, int SubAreaId, double Chance)? BestDropOf(int itemId)
    {
        // A drop that asks something, such as a season or a quest, is not one to count on.
        return BestDropOf(itemId, LeastChance, criterion => criterion is null or { Length: 0 });
    }

    /// <summary>Finds the monster of the open world most likely to drop an item to a character of a level, however seldom: most equipment drops only near its own level (D718).</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="level">The character's level.</param>
    /// <returns>The monster, a sub-area it lives in and its chance, in percent; <see langword="null"/> for an item none drops to it.</returns>
    public (int MonsterId, int SubAreaId, double Chance)? BestDropOf(int itemId, int level)
    {
        var facts = new CriterionFacts { Level = level };

        // The kinds of servers it also asks are not known here; a season or a quest is not one to count on.
        return BestDropOf(itemId, 0, criterion => criterion is null or { Length: 0 }
            || (Asked().Matches(criterion).All(code => code.Value is "PL" or "SC" or "ST") && Criterion.Parse(criterion).Evaluate(facts) is not CriterionAnswer.False));
    }

    private (int MonsterId, int SubAreaId, double Chance)? BestDropOf(int itemId, double least, Func<string?, bool> isMet)
    {
        (int, int, double Chance)? best = null;

        foreach (var drop in _tables.Drops.DropsOfItem(itemId))
        {
            if (!isMet(_tables.Drops.CriterionOf(drop)) || !_homes.Value.TryGetValue(drop.MonsterId, out var home))
                continue;

            var chance = _tables.Drops.MeanChance(drop, GradesOf(drop.MonsterId).Length);

            if (chance >= least && chance > (best?.Chance ?? 0))
                best = (drop.MonsterId, home, chance);
        }

        return best;
    }

    // The first sub-area each usual monster lives in, dungeons and those of a season aside.
    private Dictionary<int, int> HomesOfMonsters()
    {
        var homes = new Dictionary<int, int>();
        var dungeons = _tables.Dungeons.SubAreas.ToArray().ToHashSet();

        foreach (var subArea in _world.Atlas.SubAreas.ToArray())
        {
            if (dungeons.Contains(subArea.Id) || IsSeasonal(subArea))
                continue;

            foreach (var monster in _world.Atlas.MonstersOf(subArea))
            {
                if (IsUsual(monster))
                    homes.TryAdd(monster, subArea.Id);
            }
        }

        return homes;
    }

    private FarmEstimate? Of(CharacterState state, FrozenDictionary<int, long> prices, CriterionFacts facts, int[] listed, IEnumerable<long> maps, FightTactics tactics)
    {
        var met = listed.Distinct().Where(monster => IsUsual(monster) && HuntingGround.WorthOf(_tables.Monsters, monster, state.Level ?? 0) > 0).ToList();

        if (met.Count is 0)
            return null;

        var worth = new Dictionary<int, double>();

        Loot(worth, state, prices, facts, met, 1);

        if (worth.Count is 0 || OddsOf(state, met, maps, tactics) is not { TurnsToWin: < 100 } odds || GroupJudge.Share(odds) < 1)
            return null;

        return new FarmEstimate(facts.SubAreaId!.Value, worth.Values.Sum(), TimeOf(odds), GroupJudge.Share(odds), BestOf(worth)) { Items = CountsOf(worth, prices) };
    }

    // A fight a room, as measured on the Royal Gobball's 100 fights in 20 runs: its bosses in the last, among the dungeon's own monsters.
    private FarmEstimate? Of(CharacterState state, FrozenDictionary<int, long> prices, CriterionFacts facts, in Dungeon dungeon, int[] listed, FightTactics tactics)
    {
        var level = state.Level ?? 0;
        var bosses = _tables.Dungeons.BossesOf(dungeon).ToArray().Where(boss => GradesOf(boss).Length > 0).Take(DropOdds.GroupSize).ToList();
        var others = listed.Distinct().Where(monster => IsUsual(monster) && HuntingGround.WorthOf(_tables.Monsters, monster, level) > 0).ToList();
        var rooms = _tables.Dungeons.RoomsOf(dungeon).ToArray();

        if (bosses.Count is 0 || others.Count is 0 || rooms.Length is 0)
            return null;

        List<int> last = [.. bosses, .. Enumerable.Range(0, DropOdds.GroupSize - bosses.Count).Select(index => others[index % others.Count])];
        var worth = new Dictionary<int, double>();

        Loot(worth, state, prices, facts, others, rooms.Length - 1);
        Loot(worth, state, prices, facts, last, 1);

        if (worth.Count is 0
            || OddsOf(state, last, rooms, tactics) is not { TurnsToWin: < 100 } end || GroupJudge.Share(end) < 1
            || OddsOf(state, others, rooms, tactics) is not { TurnsToWin: < 100 } odds || GroupJudge.Share(odds) < 1)
        {
            return null;
        }

        var keys = _tables.Dungeons.ObjectsOf(dungeon).ToArray().Sum(key => prices.GetValueOrDefault(key.ItemId) * key.Quantity);

        return new FarmEstimate(facts.SubAreaId!.Value, worth.Values.Sum() - keys, (TimeOf(odds) * (rooms.Length - 1)) + TimeOf(end), Math.Min(GroupJudge.Share(odds), GroupJudge.Share(end)), BestOf(worth))
        {
            DungeonId = dungeon.Id,
            Items = CountsOf(worth, prices),
        };
    }

    // What the group's loot is worth on average, the monsters met as often as each other.
    private void Loot(Dictionary<int, double> worth, CharacterState state, FrozenDictionary<int, long> prices, CriterionFacts facts, List<int> met, int fights)
    {
        var prospecting = DropOdds.ProspectingOf(state);

        foreach (var monster in met)
        {
            foreach (var drop in _tables.Drops.DropsOf(monster))
            {
                if (!prices.TryGetValue(drop.ItemId, out var price) || (_tables.Drops.CriterionOf(drop) is { } criterion && Criterion.Parse(criterion).Evaluate(facts) is not CriterionAnswer.True))
                    continue;

                var chance = _tables.Drops.MeanChance(drop, GradesOf(monster).Length);

                if (chance >= LeastChance)
                    worth[drop.ItemId] = worth.GetValueOrDefault(drop.ItemId) + (DropOdds.Of(chance, prospecting) * price * DropOdds.GroupSize * fights / met.Count);
            }
        }
    }

    private FightOdds? OddsOf(CharacterState state, List<int> met, IEnumerable<long> maps, FightTactics tactics)
    {
        var members = Enumerable.Range(0, DropOdds.GroupSize).Select(index => met[index * met.Count / DropOdds.GroupSize % met.Count]).Select(monster =>
        {
            var grades = GradesOf(monster);
            var grade = grades[grades.Length / 2];

            return new MonsterInGroup(monster, grade.Grade, grade.Level);
        });
        var group = new MapMonsterGroup(-1, null, [.. members]);

        foreach (var id in maps)
        {
            if (_maps.TryGet(id, out var map) && GroupJudge.OddsOf(group, state, FightMap.Of(map), _tables, tactics) is { } odds)
                return odds;
        }

        return null;
    }

    private bool IsUsual(int monsterId)
    {
        return !_seldomMet.Contains(monsterId)
            && HuntingGround.Hunted(_tables.Monsters, monsterId)
            && _tables.Monsters.TryGetMonster(monsterId, out var monster)
            && (monster.Properties & (MonsterProperties.IsBoss | MonsterProperties.IsMiniBoss | MonsterProperties.IsQuestMonster)) is 0;
    }

    private MonsterGrade[] GradesOf(int monsterId)
    {
        return _tables.Monsters.TryGetMonster(monsterId, out var monster) ? _tables.Monsters.GradesOf(monster).ToArray() : [];
    }
}
