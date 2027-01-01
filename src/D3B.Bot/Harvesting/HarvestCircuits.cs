using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Movement;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.World;
using D3B.Engine.Criteria;
using D3B.Engine.World;

namespace D3B.Bot.Harvesting;

/// <summary>Finds the loop of maps that brings the most of the resources asked for (D707).</summary>
/// <remarks>
/// <para>
/// A map gives what the host knows of it (<see cref="MapStocks"/>). A lap costs its harvests and its map changes; an element grown back only in
/// part when the lap is over counts for that part. From the richest neighbourhoods, a loop takes in the map worth the most for the time it adds, while the
/// hour brings more; its order is then shortened (<see cref="LoopOrder"/>).
/// </para>
/// <para>
/// Measured on the owner's 2,853 harvests of 28 and 30 December 2026: 3 s a cut and 1.1 s until the next on the same map; 3.7 s a map crossed,
/// the median of 2,420; 5 resources a harvest. On its run of 4 h 45, that gives 4 h 28: 94 % of the time played, fights apart.
/// </para>
/// <para>
/// Which monsters attack is not in the client's data (D599): the sub-areas above the character's level are left out, and the runs played, which hold
/// their fights, correct the reckoning (<see cref="Corrected"/>).
/// </para>
/// </remarks>
public sealed class HarvestCircuits
{
    /// <summary>The most maps a loop holds.</summary>
    public const int MostMaps = 80;

    /// <summary>What a change of map takes on foot, in seconds, as measured.</summary>
    public const double ChangeSeconds = 3.7;

    private const double CutSeconds = 4.1;
    private const double BankSeconds = 20;
    private const double PerCut = 5;
    private const double FullAt = 0.9;
    private const double ReckoningHours = 0.25;
    private const int Near = 8;
    private const int Far = 60;
    private const int Seeds = 10;
    private const int MostCandidates = 600;
    private const int NoWay = 10_000;
    private const int MostLevel = 200;

    // The middle one of the five resources measured, which grew back in 4.8 to 12.4 min.
    private static readonly TimeSpan _unknownRegrowth = TimeSpan.FromMinutes(7.5);

    private readonly GameWorld _world;
    private readonly GameTables _tables;
    private readonly MapStocks _stocks;
    private readonly GraphicPlaces _places;
    private readonly GraphicSkills _graphics;
    private readonly Regrowths _regrowths;
    private readonly Lazy<WorldPathfinder> _paths;
    private readonly Lazy<SubAreaAccess> _access;

    /// <summary>Initializes a new instance of the <see cref="HarvestCircuits"/> class.</summary>
    /// <param name="world">The world.</param>
    /// <param name="tables">The pack's tables: the skills, the items' weights, the banks.</param>
    /// <param name="stocks">What each map gives.</param>
    /// <param name="places">Where each graphic is drawn.</param>
    /// <param name="graphics">What the host learned of the graphics.</param>
    /// <param name="regrowths">What the host learned of the resources' growing back.</param>
    public HarvestCircuits(GameWorld world, GameTables tables, MapStocks stocks, GraphicPlaces places, GraphicSkills graphics, Regrowths regrowths)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(stocks);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(regrowths);

        _world = world;
        _tables = tables;
        _stocks = stocks;
        _places = places;
        _graphics = graphics;
        _regrowths = regrowths;
        _paths = new Lazy<WorldPathfinder>(() => new WorldPathfinder(world.Graph, world.Atlas, NpcWays.Measured));
        _access = new Lazy<SubAreaAccess>(() => new SubAreaAccess(_paths.Value));
    }

    /// <summary>Corrects a reckoning by what was played: a quarter of an hour played counts as much as the reckoning, an hour four times as much.</summary>
    /// <param name="reckoned">What an hour should bring.</param>
    /// <param name="brought">What the runs played brought.</param>
    /// <param name="played">How long they lasted.</param>
    /// <returns>What an hour brings, corrected.</returns>
    public static double Corrected(double reckoned, double brought, TimeSpan played)
    {
        return ((reckoned * ReckoningHours) + brought) / (ReckoningHours + Math.Max(0, played.TotalHours));
    }

    /// <summary>Finds the loop that brings the most.</summary>
    /// <param name="items">The resources asked for.</param>
    /// <param name="state">The character, whose professions, level, zaaps and bags count, or <see langword="null"/> for one of whom nothing holds it back.</param>
    /// <param name="prices">The average prices, by item; without any for what is asked, the loop that gathers the most is sought.</param>
    /// <param name="now">The moment, which says whether the account is subscribed.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>What was found.</returns>
    public HarvestCircuitPlan Find(IReadOnlyCollection<int> items, CharacterState? state, IReadOnlyDictionary<int, long> prices, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(prices);

        var asked = items.ToHashSet();
        var skills = _tables.Jobs.Skills.ToArray().Where(skill => skill.GatheredItemId != Skill.NoItem && asked.Contains(skill.GatheredItemId)).ToList();
        var usable = state is null || state.Jobs.Count is 0 ? skills : [.. skills.Where(skill => MapHarvest.LevelOf(state, skill.JobId) >= skill.MinLevel)];
        var kept = usable.Select(skill => skill.GatheredItemId).ToHashSet();
        var unpriced = kept.Where(item => prices.GetValueOrDefault(item) <= 0).ToList();
        var worth = kept.ToFrozenDictionary(item => item, item => unpriced.Count == kept.Count ? 1.0 : prices.GetValueOrDefault(item));
        var regrowth = kept.ToFrozenDictionary(item => item, item => RegrowthOf(usable.Where(skill => skill.GatheredItemId == item)).TotalSeconds);
        var stops = StopsOf(usable, kept, worth, state, now);
        var search = new Search(this, stops, worth, regrowth, prices, state, now);
        var placed = stops.SelectMany(stop => stop.Counts.Keys).ToHashSet();
        var former = FormerOf(usable, stops, state, search);
        var best = former is null ? null : search.Reckon(search.Shortened(former));

        foreach (var seed in SeedsOf(stops, search))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var found = search.Reckon(search.Shortened(search.Grow(seed)));

            if (best is null || search.WorthOf(found) > search.WorthOf(best))
                best = found;
        }

        return new HarvestCircuitPlan(
            best is null ? null : search.Told(best),
            former is null ? null : search.Told(search.Reckon(former)),
            [.. asked.Where(item => !kept.Contains(item)).Order()],
            [.. kept.Where(item => !placed.Contains(item)).Order()],
            [.. unpriced.Order()]);
    }

    private TimeSpan RegrowthOf(IEnumerable<Skill> skills)
    {
        return skills.Select(skill => _regrowths.Reckoned(skill.Id)).FirstOrDefault(known => known is not null) ?? _unknownRegrowth;
    }

    private List<Stop> StopsOf(List<Skill> skills, HashSet<int> kept, FrozenDictionary<int, double> worth, CharacterState? state, DateTimeOffset now)
    {
        var stops = new List<Stop>();

        foreach (var map in _places.MapsOffering(skills.Select(skill => skill.Id).ToHashSet(), _graphics))
        {
            if (!_access.Value.Reaches(map) || !_world.Atlas.TryGetPosition(map, out var position) || !_world.Atlas.TryGetSubArea(position.SubAreaId, out var subArea))
                continue;

            if (state is not null && ((state.Level is { } level && subArea.Level > level) || (!state.IsSubscribedAt(now) && !subArea.BasicAccountAllowed)))
                continue;

            var counts = _stocks.Of(map).Resources.Where(pair => kept.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);

            if (counts.Count > 0)
                stops.Add(new Stop(map, position.SubAreaId, counts, counts.Sum(pair => pair.Value * worth[pair.Key]), counts.Values.Sum() * CutSeconds));
        }

        return [.. stops.OrderByDescending(stop => stop.Worth).ThenBy(stop => stop.MapId).Take(MostCandidates)];
    }

    // The richest neighbourhoods, each away from those already taken.
    private static List<int> SeedsOf(List<Stop> stops, Search search)
    {
        var order = Enumerable.Range(0, stops.Count)
            .OrderByDescending(stop => stops[stop].Worth + search.AroundOf(stop).Sum(near => stops[near.Key].Worth / (1 + near.Value)))
            .ToList();
        var taken = new List<int>();

        foreach (var stop in order)
        {
            if (taken.Count == Seeds)
                break;

            if (taken.Exists(seed => search.Changes(seed, stop) <= Near / 2))
                continue;

            taken.Add(stop);
        }

        return taken;
    }

    // What the harvest does without a loop: the richest sub-area, and each time the nearest map left (D128, D166).
    private List<int>? FormerOf(List<Skill> skills, List<Stop> stops, CharacterState? state, Search search)
    {
        if (stops.Count is 0)
            return null;

        var ranked = AutomaticPlace.Rank(
            skills.Select(skill => new HarvestTarget(skill.Id, skill.GatheredItemId, skill.JobId, skill.MinLevel, 0)),
            state?.Level ?? 0,
            state?.Jobs.ToDictionary(job => job.Key, job => job.Value.Level) ?? skills.Select(skill => skill.JobId).Distinct().ToDictionary(job => job, _ => MostLevel),
            safeLevel: true,
            isolatedMaps: false,
            _world.Atlas,
            _world.Graph,
            _places,
            _graphics);
        var held = ranked.Select(place => Enumerable.Range(0, stops.Count).Where(stop => stops[stop].SubAreaId == place.SubAreaId).ToList()).FirstOrDefault(found => found.Count > 0);

        if (held is null)
            return null;

        var order = new List<int> { held[0] };

        held.RemoveAt(0);

        while (held.Count > 0 && order.Count < MostMaps)
        {
            var next = held.MinBy(stop => search.Way(order[^1], stop));

            if (search.Way(order[^1], next) >= NoWay)
                break;

            held.Remove(next);
            order.Add(next);
        }

        return search.Way(order[^1], order[0]) < NoWay ? order : null;
    }

    private sealed record Stop(long MapId, int SubAreaId, Dictionary<int, int> Counts, double Worth, double Seconds);

    private sealed record Reckoned(List<int> Order, double Seconds, int Changes, Dictionary<int, double> Items, double Worth);

    private sealed class Search
    {
        private readonly HarvestCircuits _owner;
        private readonly List<Stop> _stops;
        private readonly FrozenDictionary<int, double> _worth;
        private readonly FrozenDictionary<int, double> _regrowth;
        private readonly IReadOnlyDictionary<int, long> _prices;
        private readonly CharacterState? _state;
        private readonly WorldPathRules _rules;
        private readonly Dictionary<long, int> _places = [];
        private readonly Dictionary<int, Dictionary<int, int>> _around = [];
        private readonly Dictionary<(int From, int To), int> _far = [];

        public Search(HarvestCircuits owner, List<Stop> stops, FrozenDictionary<int, double> worth, FrozenDictionary<int, double> regrowth, IReadOnlyDictionary<int, long> prices, CharacterState? state, DateTimeOffset now)
        {
            _owner = owner;
            _stops = stops;
            _worth = worth;
            _regrowth = regrowth;
            _prices = prices;
            _state = state;
            _rules = new WorldPathRules
            {
                Facts = state is null ? new CriterionFacts { Subscribed = true } : WorldTravel.FactsOf(state, now) with { MapId = null, SubAreaId = null, Cell = null },
                KnownZaaps = state is null ? owner._world.Atlas.Waypoints.ToArray().Select(waypoint => waypoint.MapId).ToHashSet() : state.KnownZaaps,
                Kamas = state?.Kamas ?? long.MaxValue,
                TeleportChanges = 5,
            };

            for (var i = 0; i < stops.Count; i++)
                _places[stops[i].MapId] = i;
        }

        // The other stops near one, by their map changes.
        public Dictionary<int, int> AroundOf(int stop)
        {
            if (!_around.TryGetValue(stop, out var near))
            {
                _around[stop] = near = [];

                foreach (var (map, changes) in _owner._paths.Value.Around(_stops[stop].MapId, 2 * Near, _rules))
                {
                    if (_places.TryGetValue(map, out var other) && other != stop)
                        near[other] = changes;
                }
            }

            return near;
        }

        public int Changes(int from, int to)
        {
            return from == to ? 0 : AroundOf(from).GetValueOrDefault(to, NoWay);
        }

        // The same for two stops far apart, which only the former way of going about asks for.
        public int Way(int from, int to)
        {
            if (Changes(from, to) is var near && near < NoWay)
                return near;

            if (_far.TryGetValue((from, to), out var known))
                return known;

            var reached = _owner._paths.Value.Around(_stops[from].MapId, Far, _rules);

            for (var stop = 0; stop < _stops.Count; stop++)
                _far[(from, stop)] = reached.GetValueOrDefault(_stops[stop].MapId, NoWay);

            return _far[(from, to)];
        }

        // Takes in the stop worth the most for the time it adds, and keeps the loop as it was when its hour brought the most.
        public List<int> Grow(int seed)
        {
            var order = new List<int> { seed };
            var candidates = AroundOf(seed).Keys.ToHashSet();
            var best = Reckon(order);

            while (order.Count < MostMaps && candidates.Count > 0)
            {
                (int Stop, int At, double Score) chosen = (-1, 0, 0);

                foreach (var candidate in candidates)
                {
                    var (at, added) = CheapestOf(order, candidate);

                    if (added >= NoWay)
                        continue;

                    var score = _stops[candidate].Worth / (_stops[candidate].Seconds + (added * ChangeSeconds));

                    if (score > chosen.Score)
                        chosen = (candidate, at, score);
                }

                if (chosen.Stop < 0)
                    break;

                order.Insert(chosen.At, chosen.Stop);
                candidates.Remove(chosen.Stop);
                candidates.UnionWith(AroundOf(chosen.Stop).Where(near => near.Value <= Near && !order.Contains(near.Key)).Select(near => near.Key));

                if (Reckon(order) is var reckoned && reckoned.Worth > best.Worth)
                    best = reckoned;
            }

            return best.Order;
        }

        // Where a stop is put into a loop for the fewest map changes more, and how many.
        private (int At, int Added) CheapestOf(List<int> order, int stop)
        {
            var best = (At: order.Count, Added: int.MaxValue);

            for (var i = 0; i < order.Count; i++)
            {
                var (from, to) = (order[i], order[(i + 1) % order.Count]);
                var added = Changes(from, stop) + Changes(stop, to) - Changes(from, to);

                if (added < best.Added)
                    best = (i + 1, added);
            }

            return best;
        }

        public List<int> Shortened(List<int> order)
        {
            return [.. LoopOrder.Of(order.Count, (from, to) => Way(order[from], order[to])).Select(stop => order[stop])];
        }

        public Reckoned Reckon(List<int> order)
        {
            var changes = 0;

            for (var i = 0; i < order.Count && order.Count > 1; i++)
                changes += Way(order[i], order[(i + 1) % order.Count]);

            var seconds = (changes * ChangeSeconds) + order.Sum(stop => _stops[stop].Seconds);
            var items = new Dictionary<int, double>();

            foreach (var stop in order)
            {
                foreach (var (item, count) in _stops[stop].Counts)
                    items[item] = items.GetValueOrDefault(item) + (count * PerCut * Math.Min(1, seconds / _regrowth[item]) * 3600 / seconds);
            }

            return new Reckoned([.. order], seconds, changes, items, items.Sum(pair => pair.Value * _worth[pair.Key]));
        }

        public double WorthOf(Reckoned reckoned)
        {
            return reckoned.Worth * BankOf(reckoned).Share;
        }

        public HarvestCircuit Told(Reckoned reckoned)
        {
            var (share, changes, banks) = BankOf(reckoned);
            var items = reckoned.Items.ToDictionary(pair => pair.Key, pair => pair.Value * share);

            return new HarvestCircuit([.. reckoned.Order.Select(stop => _stops[stop].MapId)], TimeSpan.FromSeconds(reckoned.Seconds), reckoned.Changes, items.Sum(pair => pair.Value * _prices.GetValueOrDefault(pair.Key)), items)
            {
                SubAreas = [.. reckoned.Order.CountBy(stop => _stops[stop].SubAreaId).OrderByDescending(pair => pair.Value).Select(pair => pair.Key)],
                BankChanges = changes,
                BanksPerHour = banks,
                Zaap = ZaapOf(reckoned.Order),
            };
        }

        // The part of an hour left to harvest once the ways to the bank and back are taken off.
        private (double Share, int? Changes, double? PerHour) BankOf(Reckoned reckoned)
        {
            var paths = _owner._paths.Value;
            var banks = _owner._tables.Banks.Banks.ToArray().Select(bank => bank.MapId).ToHashSet();
            int? changes = null;

            foreach (var vertex in paths.VerticesOf(_stops[reckoned.Order[0]].MapId))
            {
                // The bank's door is one change more.
                if (banks.Count > 0 && paths.TryFind(vertex, banks, _rules, out var path) && (changes is null || path.Steps.Count + 1 < changes))
                    changes = path.Steps.Count + 1;
            }

            if (_state is not { MaxWeight: > 0 } state || changes is null)
                return (1, changes, null);

            var weight = reckoned.Items.Sum(pair => pair.Value * (_owner._tables.Items.TryGetItem(pair.Key, out var item) ? item.Weight : 0));

            // What the bags hold now is mostly what the bank will take: a third of them is always reckoned free.
            var room = Math.Max((state.MaxWeight * FullAt) - state.Weight, state.MaxWeight / 3.0);
            var trips = weight / room;
            var hours = ((2 * changes.Value * ChangeSeconds) + BankSeconds) / 3600;

            return (1 / (1 + (trips * hours)), changes, trips / (1 + (trips * hours)));
        }

        private (long MapId, int Changes)? ZaapOf(List<int> order)
        {
            var maps = order.Select(stop => _stops[stop].MapId).ToHashSet();
            (long MapId, int Changes)? nearest = null;

            foreach (var zaap in _rules.KnownZaaps)
            {
                foreach (var (map, changes) in _owner._paths.Value.Around(zaap, (nearest?.Changes ?? 30) - 1, _rules))
                {
                    if (maps.Contains(map) && (nearest is null || changes < nearest.Value.Changes))
                        nearest = (zaap, changes);
                }
            }

            return nearest;
        }
    }
}
