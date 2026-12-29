using MemoryPack;

namespace D3B.Data.TreasureHunts;

/// <summary>The graphics each map is drawn with, by number: what two maps showing the same clue share (D659).</summary>
/// <remarks>
/// A graphic drawn on one map alone tells nothing of another, and one drawn on more than <see cref="MostMaps"/> is ground, grass
/// or a wall: neither is kept. An animated element's graphic is below 0, its numbers being of another of the client's tables.
/// </remarks>
[MemoryPackable]
public sealed partial class MapDrawings
{
    /// <summary>The name of the pack's entry.</summary>
    public const string EntryName = "maps/drawings";

    /// <summary>The most maps a graphic kept is drawn on.</summary>
    public const int MostMaps = 1500;

    /// <summary>Gets the maps, in ascending order of id.</summary>
    public ReadOnlyMemory<long> MapIds { get; }

    /// <summary>Gets, for each map, where its graphics end in <see cref="Graphics"/>; they begin where the map's before end.</summary>
    public ReadOnlyMemory<int> Ends { get; }

    /// <summary>Gets the graphics of every map, one map's after another's, ascending within a map.</summary>
    public ReadOnlyMemory<int> Graphics { get; }

    /// <summary>Initializes a new instance of the <see cref="MapDrawings"/> class.</summary>
    /// <param name="mapIds">The maps, in ascending order of id.</param>
    /// <param name="ends">Where each map's graphics end.</param>
    /// <param name="graphics">The graphics of every map.</param>
    /// <exception cref="ArgumentException">The maps are out of order, or the ends do not cover the graphics.</exception>
    [MemoryPackConstructor]
    public MapDrawings(ReadOnlyMemory<long> mapIds, ReadOnlyMemory<int> ends, ReadOnlyMemory<int> graphics)
    {
        Tables.CheckAscending(mapIds.Span, static id => id, nameof(mapIds));

        if (ends.Length != mapIds.Length || (ends.IsEmpty ? 0 : ends.Span[^1]) != graphics.Length)
            throw new ArgumentException("The ends do not cover the graphics.", nameof(ends));

        for (var i = 1; i < ends.Length; i++)
        {
            if (ends.Span[i] < ends.Span[i - 1])
                throw new ArgumentException("The ends are out of order.", nameof(ends));
        }

        MapIds = mapIds;
        Ends = ends;
        Graphics = graphics;
    }

    /// <summary>Keeps what tells maps apart of the graphics they are drawn with.</summary>
    /// <param name="drawn">The graphics of each map, by its id, none twice.</param>
    /// <returns>The drawings.</returns>
    public static MapDrawings Of(IReadOnlyDictionary<long, int[]> drawn)
    {
        ArgumentNullException.ThrowIfNull(drawn);

        var shared = drawn.Values.SelectMany(graphics => graphics).CountBy(graphic => graphic).Where(count => count.Value is > 1 and <= MostMaps).Select(count => count.Key).ToHashSet();
        var maps = drawn.Keys.Order().ToArray();
        var ends = new int[maps.Length];
        var graphics = new List<int>();

        for (var i = 0; i < maps.Length; i++)
        {
            graphics.AddRange(drawn[maps[i]].Where(shared.Contains).Order());
            ends[i] = graphics.Count;
        }

        return new MapDrawings(maps, ends, graphics.ToArray());
    }

    /// <summary>Gets the graphics of a map.</summary>
    /// <param name="mapId">The map.</param>
    /// <returns>Its graphics, ascending; none for a map the client does not hold.</returns>
    public ReadOnlySpan<int> OfMap(long mapId)
    {
        var index = MapIds.Span.BinarySearch(mapId);

        return index < 0 ? [] : Graphics.Span[(index is 0 ? 0 : Ends.Span[index - 1])..Ends.Span[index]];
    }
}
