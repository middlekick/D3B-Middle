namespace D3B.Bot.Dungeons;

/// <summary>What the tries say of the way through a dungeon (D775).</summary>
public enum DungeonRoute
{
    /// <summary>Never gone through, nor stuck in: nothing is said of it.</summary>
    Unknown,

    /// <summary>Gone through with no journey failing between its rooms.</summary>
    Simple,

    /// <summary>Gone through, a journey between two rooms having failed at least once.</summary>
    Detour,

    /// <summary>The last word of the tries is a room, an exit or a door that could not be reached.</summary>
    Stuck,
}
