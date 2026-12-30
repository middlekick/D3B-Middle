namespace D3B.Engine.World;

/// <summary>Whether a character may travel to a sub-area by the world graph (D706).</summary>
public enum SubAreaAccessKind
{
    /// <summary>A way of the graph leads from a zaap to a map of it, its criteria aside.</summary>
    Reached,

    /// <summary>The graph holds maps of it but no way there: it is entered by an NPC, a quest or an object, then travelled in as any other.</summary>
    NoWay,

    /// <summary>The graph holds no map of it: a dungeon's rooms, an expedition, a map of a quest.</summary>
    OutOfGraph,
}
