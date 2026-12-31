using MemoryPack;

namespace D3B.Data.Mounts;

/// <summary>The mounts bred in the paddocks, what each is born of, and what fills a paddock's gauges (D721).</summary>
/// <remarks>Loaded once and shared: nothing in it changes.</remarks>
[MemoryPackable]
public sealed partial class MountCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "mounts/catalog";

    /// <summary>What a mount's stamina, maturity and love must each reach before it breeds.</summary>
    /// <remarks>The client's <c>RideGaugesDataRoot</c> gives the three the same; the extraction fails once it does not.</remarks>
    public const int FullGauge = 20_000;

    /// <summary>The serenity below which the stamina rises, and from which the love does.</summary>
    public const int Calm = 0;

    /// <summary>The serenity, on either side of 0, up to which the maturity rises.</summary>
    public const int MaturityReach = 2_000;

    /// <summary>The effects a fuel fills its gauge by, by gauge.</summary>
    public static IReadOnlyDictionary<int, PaddockGauge> FuelEffects { get; } = new Dictionary<int, PaddockGauge>
    {
        [3_810] = PaddockGauge.Slapper,
        [3_812] = PaddockGauge.Patter,
        [3_814] = PaddockGauge.Blaster,
        [3_816] = PaddockGauge.Trough,
        [3_818] = PaddockGauge.DragoButt,
        [3_820] = PaddockGauge.Feeder,
    };

    /// <summary>Gets the mounts, in ascending order of item.</summary>
    public ReadOnlyMemory<Mount> Mounts { get; }

    /// <summary>Gets their parents, sliced by <see cref="Mount.FirstPair"/> and <see cref="Mount.PairCount"/>.</summary>
    public ReadOnlyMemory<MountPair> Pairs { get; }

    /// <summary>Gets the fuels, in ascending order of item.</summary>
    public ReadOnlyMemory<PaddockFuel> Fuels { get; }

    /// <summary>Gets the parts of a paddock's gauge, the lowest first; the six gauges have the same.</summary>
    public ReadOnlyMemory<PaddockTier> Tiers { get; }

    /// <summary>Initializes a new instance of the <see cref="MountCatalog"/> class.</summary>
    /// <param name="mounts">The mounts, in strictly ascending order of item.</param>
    /// <param name="pairs">Their parents, in the order of their slices.</param>
    /// <param name="fuels">The fuels, in strictly ascending order of item.</param>
    /// <param name="tiers">The parts of a gauge, in strictly ascending order.</param>
    /// <exception cref="ArgumentException">A table is not in strictly ascending order, or its slices do not follow one another.</exception>
    [MemoryPackConstructor]
    public MountCatalog(ReadOnlyMemory<Mount> mounts, ReadOnlyMemory<MountPair> pairs, ReadOnlyMemory<PaddockFuel> fuels, ReadOnlyMemory<PaddockTier> tiers)
    {
        Tables.CheckAscending(mounts.Span, static mount => mount.ItemId, nameof(mounts));
        Tables.CheckSlices(mounts.Span, static mount => (mount.FirstPair, mount.PairCount), pairs.Length, nameof(pairs));
        Tables.CheckAscending(fuels.Span, static fuel => fuel.ItemId, nameof(fuels));
        Tables.CheckAscending(tiers.Span, static tier => tier.Cap, nameof(tiers));

        Mounts = mounts;
        Pairs = pairs;
        Fuels = fuels;
        Tiers = tiers;
    }

    /// <summary>Finds a mount.</summary>
    /// <param name="itemId">Its item.</param>
    /// <param name="mount">The mount, when it is one.</param>
    /// <returns>Whether the item is a mount that breeds.</returns>
    public bool TryGetMount(int itemId, out Mount mount)
    {
        return Tables.TryFind(Mounts.Span, itemId, static row => row.ItemId, out mount);
    }

    /// <summary>Gets what a mount is born of.</summary>
    /// <param name="mount">A mount of the catalog.</param>
    /// <returns>The pairs, none for a wild one.</returns>
    public ReadOnlySpan<MountPair> PairsOf(in Mount mount)
    {
        return Pairs.Span.Slice(mount.FirstPair, mount.PairCount);
    }
}
