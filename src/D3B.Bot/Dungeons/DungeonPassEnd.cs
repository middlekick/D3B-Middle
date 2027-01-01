namespace D3B.Bot.Dungeons;

/// <summary>How a try at a dungeon ended, each cause apart (D774).</summary>
public enum DungeonPassEnd
{
    /// <summary>Not ended: under way, or cut by a stop, a disconnection or D3B's closing.</summary>
    Open,

    /// <summary>Gone through, out of it by its exit.</summary>
    Done,

    /// <summary>A fight was lost.</summary>
    Lost,

    /// <summary>The door was not gone through: no way to it, or its keeper let nobody in.</summary>
    Door,

    /// <summary>Stuck inside: a room left or the exit could not be reached.</summary>
    Rooms,
}
