using System.Collections.Frozen;
using D3B.Bot.Interactives;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.World;

namespace D3B.Bot.Crafting;

/// <summary>Where the workshops stand: the maps drawing what the host saw offer their skill, else the rooms behind the doors the client's world map marks (D703).</summary>
/// <remarks>The pack holds no element's skill: a room says whether it has the workshop once the character is in it.</remarks>
public sealed class WorkshopDirectory
{
    // How far a room lies behind its door: a workshop on a house's second floor is two ways in.
    private const int RoomsDeep = 2;

    // What the client's world map marks each profession's workshops with.
    private static readonly FrozenDictionary<int, int[]> _hints = new Dictionary<int, int[]>
    {
        [2] = [305],
        [11] = [309],
        [13] = [314],
        [15] = [307],
        [16] = [302],
        [24] = [310],
        [26] = [301],
        [27] = [315],
        [28] = [311],
        [36] = [312],
        [41] = [303, 306],
        [60] = [319],
        [65] = [317],
        [79] = [478],
    }.ToFrozenDictionary();

    private readonly GameWorld _world;
    private readonly GameTables _tables;
    private readonly GraphicPlaces _places;
    private readonly GraphicSkills _graphics;
    private readonly Lazy<FrozenSet<long>> _outdoors;

    /// <summary>Initializes a new instance of the <see cref="WorkshopDirectory"/> class.</summary>
    /// <param name="world">The pack's world.</param>
    /// <param name="tables">The pack's tables: the skills, and the hints of the world map.</param>
    /// <param name="places">Where each graphic is drawn.</param>
    /// <param name="graphics">What the host learned of the graphics.</param>
    public WorkshopDirectory(GameWorld world, GameTables tables, GraphicPlaces places, GraphicSkills graphics)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(graphics);

        _world = world;
        _tables = tables;
        _places = places;
        _graphics = graphics;
        _outdoors = new Lazy<FrozenSet<long>>(() => world.Atlas.Positions.ToArray().Where(position => position.WorldMap >= 0).Select(position => position.MapId).ToFrozenSet());
    }

    /// <summary>Finds the maps where a skill's workshop stands, or may stand.</summary>
    /// <param name="skillId">The skill.</param>
    /// <param name="without">The maps found to have none.</param>
    /// <returns>The maps, those seen to have one alone while any is left; none when nothing says where it stands.</returns>
    public IReadOnlySet<long> MapsOf(int skillId, IReadOnlySet<long> without)
    {
        ArgumentNullException.ThrowIfNull(without);

        var seen = _places.MapsOffering(new HashSet<int> { skillId }, _graphics).Where(map => !without.Contains(map)).ToHashSet();

        if (seen.Count > 0 || !_tables.Jobs.TryGetSkill(skillId, out var skill) || skill.JobId is Job.Base || !_hints.TryGetValue(skill.JobId, out var marks))
            return seen;

        return _tables.Hints.Hints.ToArray().Where(hint => marks.Contains(hint.Gfx)).SelectMany(hint => RoomsOf(hint.MapId)).Where(map => !without.Contains(map)).ToHashSet();
    }

    // The map marked, and the rooms its doors lead to.
    private HashSet<long> RoomsOf(long mapId)
    {
        var rooms = new HashSet<long> { mapId };
        var at = new List<long> { mapId };

        for (var depth = 0; depth < RoomsDeep; depth++)
        {
            at = [.. at.SelectMany(ReachedFrom).Where(map => !_outdoors.Value.Contains(map) && rooms.Add(map))];
        }

        return rooms;
    }

    private List<long> ReachedFrom(long mapId)
    {
        var graph = _world.Graph;
        var reached = new List<long>();

        for (var zone = 0; zone <= WorldVertex.MaxZone; zone++)
        {
            if (!graph.TryGetVertex(mapId, zone, out var vertex))
                continue;

            foreach (var edge in graph.EdgesFrom(vertex))
                reached.Add(graph.Vertices.Span[edge.To].MapId);
        }

        return reached;
    }
}
