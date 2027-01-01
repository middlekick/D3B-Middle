namespace D3B.App.ViewModels.World;

/// <summary>What the map can show over the world, besides its points of interest and its resources (D806).</summary>
internal enum WorldLayerKind
{
    /// <summary>The monsters of each sub-area.</summary>
    Monsters,

    /// <summary>The archmonsters met, each where it was last seen.</summary>
    Archmonsters,

    /// <summary>The quests the character can begin, where they begin.</summary>
    Quests,

    /// <summary>The achievements left, in the sub-areas of their monsters.</summary>
    Achievements,

    /// <summary>The NPCs met, and those quests begin with.</summary>
    Npcs,

    /// <summary>The passages shut to the character, with what shuts them (D809).</summary>
    Closed,
}
