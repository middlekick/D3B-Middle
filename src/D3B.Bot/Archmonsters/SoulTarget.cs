using System.Collections.Immutable;

namespace D3B.Bot.Archmonsters;

/// <summary>A monster whose soul may be captured for "L'éternelle moisson": an archmonster, or a dungeon's guardian (D709).</summary>
public sealed record SoulTarget
{
    /// <summary>Gets the monster's id in the client's table.</summary>
    public required int MonsterId { get; init; }

    /// <summary>Gets the monster's name, a text's id.</summary>
    public required int NameId { get; init; }

    /// <summary>Gets whether it is met in a dungeon's last room alone.</summary>
    public bool IsGuardian { get; init; }

    /// <summary>Gets the quest's step that asks for it, from 1; 0 when none does.</summary>
    public int Stage { get; init; }

    /// <summary>Gets that step's id in the client's table; 0 when none does.</summary>
    public int StepId { get; init; }

    /// <summary>Gets the objective's id in the client's table; 0 when none does.</summary>
    public int ObjectiveId { get; init; }

    /// <summary>Gets the lowest level it is met at.</summary>
    public int LeastLevel { get; init; }

    /// <summary>Gets the highest level it is met at.</summary>
    public int MostLevel { get; init; }

    /// <summary>Gets the plain monster an archmonster takes the place of; 0 for a guardian.</summary>
    public int OriginalId { get; init; }

    /// <summary>Gets the sub-areas an archmonster lives in, dungeons left out.</summary>
    public ImmutableArray<int> SubAreas { get; init; } = [];

    /// <summary>Gets the dungeon a guardian is beaten in, the easiest of those that hold it; 0 for an archmonster.</summary>
    public int DungeonId { get; init; }
}
