using D3B.Data.World;

namespace D3B.Engine.World;

/// <summary>Tells which sub-areas a character travels to by the world graph, from any zaap, and how many of their maps are insides (D706).</summary>
/// <remarks>
/// Measured on 3.8.4.9: of the client's 590 sub-areas, 301 are reached so, 101 are in the graph with no way there, 157 have no map in it, and
/// 31 have no map at all. The criteria of the ways are left aside: they are the character's, and its journey says when one stops it.
/// </remarks>
public sealed class SubAreaAccess
{
    private readonly Dictionary<int, SubAreaAccessKind> _kinds = [];
    private readonly Dictionary<int, int> _insides = [];
    private readonly HashSet<long> _reached;

    /// <summary>Initializes a new instance of the <see cref="SubAreaAccess"/> class, which goes through the whole graph once.</summary>
    /// <param name="world">The world: its graph, its atlas, and the ways its NPCs open.</param>
    public SubAreaAccess(WorldPathfinder world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _reached = Reach(world);

        foreach (var position in world.Atlas.Positions.Span)
        {
            var kind = _reached.Contains(position.MapId) ? SubAreaAccessKind.Reached : world.Graph.Contains(position.MapId) ? SubAreaAccessKind.NoWay : SubAreaAccessKind.OutOfGraph;

            if (!_kinds.TryGetValue(position.SubAreaId, out var known) || kind < known)
                _kinds[position.SubAreaId] = kind;

            if (position.WorldMap < 0 && kind is not SubAreaAccessKind.OutOfGraph)
                _insides[position.SubAreaId] = _insides.GetValueOrDefault(position.SubAreaId) + 1;
        }
    }

    private static HashSet<long> Reach(WorldPathfinder world)
    {
        var graph = world.Graph;
        var vertices = graph.Vertices.Span;
        var ways = world.NpcWays.ToLookup(way => way.MapId, way => way.ToMapId);
        var maps = new HashSet<long>();
        var seen = new HashSet<int>();
        var next = new Queue<int>();

        void Enter(long map)
        {
            for (var zone = 1; zone <= WorldVertex.MaxZone; zone++)
            {
                if (graph.TryGetVertex(map, zone, out var vertex) && seen.Add(vertex))
                    next.Enqueue(vertex);
            }
        }

        foreach (var waypoint in world.Atlas.Waypoints.Span)
            Enter(waypoint.MapId);

        while (next.TryDequeue(out var vertex))
        {
            var map = vertices[vertex].MapId;

            if (maps.Add(map))
            {
                foreach (var to in ways[map])
                    Enter(to);
            }

            foreach (var edge in graph.EdgesFrom(vertex))
            {
                if (seen.Add(edge.To))
                    next.Enqueue(edge.To);
            }
        }

        return maps;
    }

    /// <summary>Tells whether a character may travel to a sub-area.</summary>
    /// <param name="subAreaId">The sub-area.</param>
    /// <returns>Whether it may; <see cref="SubAreaAccessKind.OutOfGraph"/> for one without a map.</returns>
    public SubAreaAccessKind Of(int subAreaId)
    {
        return _kinds.GetValueOrDefault(subAreaId, SubAreaAccessKind.OutOfGraph);
    }

    /// <summary>Tells whether a way of the graph leads from a zaap to a map.</summary>
    /// <param name="mapId">The map.</param>
    /// <returns>Whether one does.</returns>
    public bool Reaches(long mapId)
    {
        return _reached.Contains(mapId);
    }

    /// <summary>Counts the insides of a sub-area the graph holds: houses, floors, mines, caves.</summary>
    /// <param name="subAreaId">The sub-area.</param>
    /// <returns>How many.</returns>
    public int InsidesOf(int subAreaId)
    {
        return _insides.GetValueOrDefault(subAreaId);
    }
}
