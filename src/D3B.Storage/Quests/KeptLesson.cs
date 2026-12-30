namespace D3B.Storage.Quests;

/// <summary>How a quest's objective was met, as the database keeps it (D664).</summary>
public sealed class KeptLesson
{
    /// <summary>Gets the objective.</summary>
    public int ObjectiveId { get; init; }

    /// <summary>Gets the map it was met on.</summary>
    public long MapId { get; init; }

    /// <summary>Gets the NPC talked to; 0 for none.</summary>
    public int NpcId { get; init; }

    /// <summary>Gets the element used; 0 for none.</summary>
    public int ElementId { get; init; }

    /// <summary>Gets the replies given, in order, separated by commas; then, after a semicolon each, the acts of a step shown (D705).</summary>
    public string Replies { get; init; } = "";
}
