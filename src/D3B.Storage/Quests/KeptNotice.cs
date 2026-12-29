namespace D3B.Storage.Quests;

/// <summary>Where a wanted notice hangs, as the database keeps it (D665).</summary>
public sealed class KeptNotice
{
    /// <summary>Gets the quest it starts.</summary>
    public int QuestId { get; init; }

    /// <summary>Gets its board's map.</summary>
    public long MapId { get; init; }

    /// <summary>Gets its element on the map.</summary>
    public int ElementId { get; init; }
}
