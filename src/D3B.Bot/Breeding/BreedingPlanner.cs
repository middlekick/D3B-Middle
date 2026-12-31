using System.Numerics;
using D3B.Bot.Fights;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>Works out the way to a mount: which parents, how many of each, how long and at what cost (D722).</summary>
/// <remarks>
/// <para>
/// From the client's data come the pairs, the gauges, what a fuel gives, what a gauge loses at each beat and the recipes. Two
/// numbers it does not hold: the beat, 10 seconds by the players' guides of an earlier version, and the chance of a birth, an
/// option. So a plan is an estimate, and it errs on the long side: a young of another kind than the one wanted counts for nothing.
/// </para>
/// <para>
/// A mount breeds once, then two that bred, of the same species and generation, make one that breeds again: n mounts breed
/// 2n - 1 times. Whether males and females come out even is left to chance.
/// </para>
/// </remarks>
public sealed class BreedingPlanner
{
    /// <summary>How many mounts a paddock holds.</summary>
    public const int PaddockRoom = 10;

    /// <summary>How long a paddock's gauge takes between two losses.</summary>
    public static readonly TimeSpan Beat = TimeSpan.FromSeconds(10);

    // The stamina and the maturity rise together, the love after them.
    private const int PointsInTurn = 2 * MountCatalog.FullGauge;

    private static readonly PaddockGauge[] _gauges = [PaddockGauge.Blaster, PaddockGauge.Trough, PaddockGauge.DragoButt];

    private readonly GameTables _tables;

    /// <summary>Initializes a new instance of the <see cref="BreedingPlanner"/> class.</summary>
    /// <param name="tables">The pack's tables.</param>
    public BreedingPlanner(GameTables tables)
    {
        _tables = tables;
    }

    /// <summary>Tells how many mounts breed a number of times, those owned counted.</summary>
    /// <param name="uses">How many times.</param>
    /// <param name="fertile">How many owned can breed.</param>
    /// <param name="sterile">How many owned bred already.</param>
    /// <param name="clones">Whether two that bred make one that breeds again.</param>
    /// <returns>How many are lacking.</returns>
    public static long Lacking(long uses, int fertile, int sterile, bool clones)
    {
        if (uses <= fertile)
            return 0;

        // n fertile and s that bred breed 2n + s - 1 times.
        return clones ? Math.Max(0, ((uses + 2 - sterile) / 2) - fertile) : uses - fertile;
    }

    /// <summary>Works out the way to a mount.</summary>
    /// <param name="target">The mount wanted.</param>
    /// <param name="count">How many of it.</param>
    /// <param name="owned">The mounts owned.</param>
    /// <param name="prices">The average prices, by item.</param>
    /// <param name="options">What to count on.</param>
    /// <returns>The way.</returns>
    public BreedingPlan Plan(in Mount target, int count, IReadOnlyCollection<OwnedMount> owned, IReadOnlyDictionary<int, long> prices, BreedingOptions options)
    {
        ArgumentNullException.ThrowIfNull(owned);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(options);

        var chance = Math.Clamp(options.Chance, BreedingOptions.LeastChance, 100) / 100.0;
        var tier = _tables.Mounts.Tiers.Span[Math.Clamp(options.Tier, 0, _tables.Mounts.Tiers.Length - 1)];
        var fuels = _gauges.Select(gauge => FuelOf(gauge, tier, prices)).ToArray();
        var net = PriceOf(MountCapture.Nets.Single(net => net.Value.Race is null).Key, prices);
        var search = new Search(_tables.Mounts, prices, options, net ?? 0, fuels.Sum(fuel => fuel.PerPoint) * MountCatalog.FullGauge * 2 / PaddockRoom, chance);
        var uses = new Dictionary<int, long> { [target.ItemId] = 0 };
        var steps = new List<BreedingStep>();
        var loads = new SortedDictionary<int, (long Mounts, long Uses)>();

        // The parents of a mount are of lower generations: each is met once all that breed it are.
        while (uses.Count > 0)
        {
            var mount = uses.Keys.Select(Mount).OrderByDescending(mount => mount.Generation).ThenBy(mount => mount.ItemId).First();

            uses.Remove(mount.ItemId, out var used);

            var isTarget = mount.ItemId == target.ItemId;
            var own = owned.Where(one => one.ItemId == mount.ItemId && (isTarget || !one.IsSenile)).ToArray();
            var lacking = isTarget ? Math.Max(0, count - own.Length) : Lacking(used, own.Count(one => one.IsFertile), own.Count(one => one.IsSterile), options.Clones);
            var (_, source, pair) = search.Best(mount);
            var matings = lacking > 0 && pair is not null ? (long)Math.Ceiling(lacking / chance) : 0;

            steps.Add(new BreedingStep(mount, source, pair, used, own.Length, lacking, matings));

            if (matings is 0 || pair is not { } parents)
                continue;

            foreach (var parent in new[] { parents.First, parents.Second })
                uses[parent] = uses.GetValueOrDefault(parent) + matings;

            var load = loads.GetValueOrDefault(mount.Generation);

            loads[mount.Generation] = (load.Mounts + (2 * matings), Math.Max(load.Uses, matings));
        }

        steps.Reverse();

        // A mount breeds again only once cloned and raised anew: n of them breed in as many turns as n halves.
        var paddocks = Math.Max(1, options.Paddocks);
        var fills = loads.Values.Sum(load => Fills(load.Mounts));
        var turns = loads.Values.Sum(load => Math.Max((Fills(load.Mounts) + paddocks - 1) / paddocks, options.Clones ? BitOperations.Log2((ulong)load.Uses) + 1 : 1));
        var seconds = turns * (PointsInTurn / (double)tier.Points) * Beat.TotalSeconds;

        // Before a gauge acts at a tier's pace, it holds what the tiers below do.
        var filled = Filled(tier, fills, Math.Min(paddocks, fills), fuels, prices);
        var bought = steps.Where(step => step.Source is BreedingSource.Purchase).ToArray();
        var captures = steps.Where(step => step.Source is BreedingSource.Capture).Sum(step => step.Lacking);

        return new BreedingPlan(
            steps,
            fills,
            seconds < TimeSpan.MaxValue.TotalSeconds ? TimeSpan.FromSeconds(seconds) : TimeSpan.MaxValue,
            [.. filled.Select(fuel => (fuel.Fuel, fuel.Count))],
            filled.Sum(fuel => fuel.Count * (fuel.Price ?? 0)),
            captures * (net ?? 0),
            bought.Sum(step => step.Lacking * prices.GetValueOrDefault(step.Mount.ItemId)),
            filled.Count(fuel => fuel.Price is null) + (captures > 0 && net is null ? 1 : 0));
    }

    private static long Fills(long mounts)
    {
        return (mounts + PaddockRoom - 1) / PaddockRoom;
    }

    private Mount Mount(int itemId)
    {
        return _tables.Mounts.TryGetMount(itemId, out var mount) ? mount : throw new ArgumentException($"Item {itemId} is no mount.", nameof(itemId));
    }

    private long? PriceOf(int itemId, IReadOnlyDictionary<int, long> prices)
    {
        long? average = prices.GetValueOrDefault(itemId) is > 0 and var price ? price : null;

        return CraftCost.Of(_tables.Recipes, itemId, prices) is { } crafted && !(crafted > average) ? crafted : average;
    }

    // Each tier below is filled once a paddock with its own fuels, cheaper than those that go on filling above.
    private (PaddockFuel Fuel, long Count, long? Price)[] Filled(PaddockTier tier, long fills, long paddocks, (PaddockFuel Fuel, long? Price, double PerPoint)[] fuels, IReadOnlyDictionary<int, long> prices)
    {
        var parts = fuels.Select(fuel => (fuel.Fuel, fuel.Price, Points: fills * MountCatalog.FullGauge)).ToList();
        var floor = 0;

        foreach (var below in _tables.Mounts.Tiers.ToArray().Where(below => below.Cap < tier.Cap).OrderBy(below => below.Cap))
        {
            var height = (below.Cap - floor) * paddocks;

            parts.AddRange(_gauges.Select(gauge => FuelOf(gauge, below, prices)).Select(fuel => (fuel.Fuel, fuel.Price, Points: height)));
            floor = below.Cap;
        }

        return
        [
            .. parts.Where(part => part.Points > 0).GroupBy(part => (part.Fuel, part.Price))
                .Select(group => (group.Key.Fuel, (group.Sum(part => part.Points) + group.Key.Fuel.Points - 1) / group.Key.Fuel.Points, group.Key.Price))
        ];
    }

    // The cheapest by the point of those that fill the gauge up to the tier, one without a price last.
    private (PaddockFuel Fuel, long? Price, double PerPoint) FuelOf(PaddockGauge gauge, PaddockTier tier, IReadOnlyDictionary<int, long> prices)
    {
        return _tables.Mounts.Fuels.ToArray()
            .Where(fuel => fuel.Gauge == gauge && fuel.Cap >= tier.Cap)
            .Select(fuel => (Fuel: fuel, Price: PriceOf(fuel.ItemId, prices)))
            .Select(fuel => (fuel.Fuel, fuel.Price, PerPoint: (fuel.Price ?? 0) / (double)fuel.Fuel.Points))
            .OrderBy(fuel => fuel.Price is null)
            .ThenBy(fuel => fuel.PerPoint)
            .First();
    }

    // The cheapest way to one of a mount, its parents' own counted.
    private sealed class Search
    {
        private readonly MountCatalog _mounts;
        private readonly IReadOnlyDictionary<int, long> _prices;
        private readonly BreedingOptions _options;
        private readonly double _net;
        private readonly double _raising;
        private readonly double _chance;
        private readonly Dictionary<int, (double Cost, BreedingSource Source, MountPair? Pair)> _best = [];

        public Search(MountCatalog mounts, IReadOnlyDictionary<int, long> prices, BreedingOptions options, double net, double raising, double chance)
        {
            _mounts = mounts;
            _prices = prices;
            _options = options;
            _net = net;
            _raising = raising;
            _chance = chance;
        }

        public (double Cost, BreedingSource Source, MountPair? Pair) Best(Mount mount)
        {
            if (_best.TryGetValue(mount.ItemId, out var known))
                return known;

            var best = (Cost: mount.IsWild ? _net : double.MaxValue, Source: mount.IsWild ? BreedingSource.Capture : BreedingSource.Birth, Pair: (MountPair?)null);

            foreach (var pair in _mounts.PairsOf(mount).ToArray())
            {
                var cost = ((CostOf(pair.First) + CostOf(pair.Second)) * (_options.Clones ? 0.5 : 1) + _raising) / _chance;

                if (best.Pair is null || cost < best.Cost)
                    best = (cost, BreedingSource.Birth, pair);
            }

            if (_options.Buys && _prices.GetValueOrDefault(mount.ItemId) is > 0 and var price && price < best.Cost)
                best = (price, BreedingSource.Purchase, null);

            return _best[mount.ItemId] = best;
        }

        private double CostOf(int itemId)
        {
            return _mounts.TryGetMount(itemId, out var mount) ? Best(mount).Cost : 0;
        }
    }
}
