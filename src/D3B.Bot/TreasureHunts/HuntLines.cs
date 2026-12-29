using System.Collections.Immutable;
using D3B.Data.World;

namespace D3B.Bot.TreasureHunts;

/// <summary>The maps a hunt's step may lead to: those straight ahead of the flag before, in the same world (D659).</summary>
/// <remarks>
/// Measured on the hunt of 2026-12-29: its 11 flags all stood straight ahead, 1 to 9 maps away, by the maps' coordinates and not
/// by their neighbours, a way that crosses from one family of maps to another being cut where the client names no neighbour.
/// </remarks>
internal sealed class HuntLines
{
    /// <summary>The furthest a step leads, in maps: the game's own rule.</summary>
    public const int MostMaps = 10;

    private readonly WorldAtlas _atlas;
    private readonly ILookup<(int World, int X, int Y), long> _maps;

    public HuntLines(WorldAtlas atlas)
    {
        _atlas = atlas;
        _maps = atlas.Positions.ToArray().Where(position => position.WorldMap > 0).ToLookup(position => ((int)position.WorldMap, (int)position.X, (int)position.Y), position => position.MapId);
    }

    /// <summary>Gets the maps ahead of a map, nearest first.</summary>
    /// <param name="mapId">The map the step starts from.</param>
    /// <param name="direction">0 east, 2 south, 4 west, 6 north.</param>
    /// <returns>For each place ahead the maps at it, several where the client has several, a place with none left out; none from a map of no world or in no such direction.</returns>
    public ImmutableHashSet<long>[] Ahead(long mapId, int direction)
    {
        (int X, int Y) way = direction switch
        {
            0 => (1, 0),
            2 => (0, 1),
            4 => (-1, 0),
            6 => (0, -1),
            _ => (0, 0),
        };

        if (way is (0, 0) || !_atlas.TryGetPosition(mapId, out var from) || from.WorldMap <= 0)
            return [];

        return
        [
            .. Enumerable.Range(1, MostMaps)
                .Select(step => _maps[(from.WorldMap, from.X + (way.X * step), from.Y + (way.Y * step))].ToImmutableHashSet())
                .Where(maps => !maps.IsEmpty),
        ];
    }
}
