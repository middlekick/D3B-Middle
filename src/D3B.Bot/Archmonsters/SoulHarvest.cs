using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Data;
using D3B.Data.Items;
using D3B.Data.Monsters;
using D3B.Data.Quests;
using D3B.Data.World;

namespace D3B.Bot.Archmonsters;

/// <summary>The souls of "L'éternelle moisson", the quest of the Dofus Ocre: the archmonsters and guardians, the step each is asked for at, and what a character holds or gave of them (D709).</summary>
/// <remarks>
/// Measured on the client 3.8.4.9: the quest asks for 51 guardians over its first 3 steps and 286 archmonsters over the 15 after,
/// one soul each; 20 of the 306 archmonsters are asked for by none. A soul is an item of its own since the client's 3.5, naming
/// its monster by an effect, or one of the souls an older stone holds.
/// </remarks>
public sealed class SoulHarvest
{
    /// <summary>The quest "L'éternelle moisson", by its id in the client's table.</summary>
    public const int QuestId = 439;

    private readonly int _questId;
    private readonly FrozenDictionary<int, SoulTarget> _byMonster;
    private readonly FrozenDictionary<int, ImmutableArray<int>> _soulItems;

    /// <summary>Gets every archmonster and every guardian the quest asks for: the quest's in its order, then the others by level.</summary>
    public ImmutableArray<SoulTarget> Targets { get; }

    /// <summary>Gets how many of the quest's steps ask for souls.</summary>
    public int Stages { get; }

    /// <summary>Initializes a new instance of the <see cref="SoulHarvest"/> class.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="atlas">The world's sub-areas.</param>
    /// <param name="questId">The quest that asks for the souls.</param>
    public SoulHarvest(GameTables tables, WorldAtlas atlas, int questId = QuestId)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(atlas);

        _questId = questId;

        // A dungeon with several guardians gives one item for them all: eleven do.
        _soulItems = tables.ItemLines.Lines.ToArray()
            .Where(line => line.EffectId is ItemLineCatalog.SoulEffect)
            .GroupBy(line => line.ItemId, line => line.Min)
            .ToFrozenDictionary(soul => soul.Key, soul => soul.ToImmutableArray());

        QuestObjective[] objectives = tables.Quests.TryGetQuest(questId, out var quest)
            ? [.. tables.Quests.ObjectivesOf(quest).ToArray().Where(objective => objective.Kind is QuestObjectiveKind.BringSouls && objective.Detail > 0)]
            : [];

        // The quest's objectives come in the order of its steps, whose ids go up with it.
        var steps = objectives.Select(objective => objective.StepId).Distinct().Order().ToList();
        var asked = objectives.DistinctBy(objective => objective.Detail).ToDictionary(objective => objective.Detail);
        var lairs = LairsOf(tables, atlas);
        var originals = tables.Monsters.Monsters.ToArray().Where(monster => monster.CorrespondingMiniBossId > 0).DistinctBy(monster => monster.CorrespondingMiniBossId).ToDictionary(monster => (int)monster.CorrespondingMiniBossId, monster => monster.Id);
        var targets = new List<SoulTarget>();

        foreach (var monster in tables.Monsters.Monsters.Span)
        {
            var isArchmonster = (monster.Properties & MonsterProperties.IsMiniBoss) is not 0;

            if (!isArchmonster && !asked.ContainsKey(monster.Id))
                continue;

            var grades = tables.Monsters.GradesOf(monster).ToArray();
            var objective = asked.GetValueOrDefault(monster.Id);

            targets.Add(new SoulTarget
            {
                MonsterId = monster.Id,
                NameId = monster.NameId,
                IsGuardian = !isArchmonster,
                Stage = steps.IndexOf(objective.StepId) + 1,
                StepId = objective.StepId,
                ObjectiveId = objective.Id,
                LeastLevel = grades.Length is 0 ? 0 : grades.Min(grade => grade.Level),
                MostLevel = grades.Length is 0 ? 0 : grades.Max(grade => grade.Level),
                OriginalId = isArchmonster ? originals.GetValueOrDefault(monster.Id) : 0,
                SubAreas = isArchmonster ? lairs.GetValueOrDefault(monster.Id, []) : [],
                DungeonId = isArchmonster ? 0 : tables.Dungeons.Dungeons.ToArray().Where(dungeon => tables.Dungeons.BossesOf(dungeon).Contains(monster.Id)).OrderBy(dungeon => dungeon.OptimalLevel).ThenBy(dungeon => dungeon.Id).FirstOrDefault().Id,
            });
        }

        Stages = steps.Count;
        Targets = [.. targets.OrderBy(target => target.Stage is 0 ? int.MaxValue : target.Stage).ThenBy(target => target.LeastLevel).ThenBy(target => target.MonsterId)];
        _byMonster = Targets.ToFrozenDictionary(target => target.MonsterId);
    }

    private static Dictionary<int, ImmutableArray<int>> LairsOf(GameTables tables, WorldAtlas atlas)
    {
        // A dungeon's rooms show no archmonster of the open world.
        var dungeons = tables.Dungeons.SubAreas.ToArray().ToHashSet();
        var lairs = new Dictionary<int, ImmutableArray<int>>();

        foreach (var subArea in atlas.SubAreas.Span)
        {
            if (dungeons.Contains(subArea.Id))
                continue;

            foreach (var monster in atlas.MonstersOf(subArea))
                lairs[monster] = lairs.GetValueOrDefault(monster, []).Add(subArea.Id);
        }

        return lairs;
    }

    /// <summary>Finds a monster's soul.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>What is known of it; null for a monster no soul is sought of.</returns>
    public SoulTarget? Find(int monsterId)
    {
        return _byMonster.GetValueOrDefault(monsterId);
    }

    /// <summary>Tells whether an item is a captured soul.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether it is.</returns>
    public bool IsSoul(int itemId)
    {
        return _soulItems.ContainsKey(itemId);
    }

    /// <summary>Counts the souls a character's bags hold.</summary>
    /// <param name="state">The character's state.</param>
    /// <returns>How many of each monster's.</returns>
    public Dictionary<int, long> InBags(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var souls = new Dictionary<int, long>();

        foreach (var stack in state.Inventory.Values)
        {
            foreach (var monster in _soulItems.GetValueOrDefault(stack.ItemId, stack.Souls))
                souls[monster] = souls.GetValueOrDefault(monster) + stack.Quantity;
        }

        return souls;
    }

    /// <summary>Counts the souls a character holds, in its bags and its account's bank.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="bank">The bank as last read; null when it never was.</param>
    /// <returns>How many of each monster's.</returns>
    public Dictionary<int, long> Held(CharacterState state, KnownBank? bank)
    {
        var souls = InBags(state);

        foreach (var (itemId, count) in bank?.Items ?? FrozenDictionary<int, long>.Empty)
        {
            foreach (var monster in _soulItems.GetValueOrDefault(itemId, []))
                souls[monster] = souls.GetValueOrDefault(monster) + count;
        }

        foreach (var (monster, count) in bank?.Souls ?? FrozenDictionary<int, long>.Empty)
            souls[monster] = souls.GetValueOrDefault(monster) + count;

        return souls;
    }

    /// <summary>Tells where a character is with a soul.</summary>
    /// <param name="target">The soul.</param>
    /// <param name="state">The character's state.</param>
    /// <param name="held">What it holds, as <see cref="Held"/> counts it.</param>
    /// <returns>Where it is; one given is said so though another is held.</returns>
    public SoulStanding StandingOf(SoulTarget target, CharacterState state, IReadOnlyDictionary<int, long> held)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(held);

        if (IsGiven(target, state))
            return SoulStanding.Given;

        if (held.GetValueOrDefault(target.MonsterId) > 0)
            return SoulStanding.Held;

        return target.Stage is 0 ? SoulStanding.OutOfQuest : SoulStanding.Missing;
    }

    private bool IsGiven(SoulTarget target, CharacterState state)
    {
        if (target.Stage is 0)
            return false;

        if (state.FinishedQuests.Contains(_questId))
            return true;

        return state.Quests.TryGetValue(_questId, out var progress)
            && progress.StepId is { } step
            && (target.StepId < step || (target.StepId == step && !progress.Objectives.Contains(target.ObjectiveId)));
    }
}
