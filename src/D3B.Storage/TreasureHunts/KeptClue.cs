namespace D3B.Storage.TreasureHunts;

/// <summary>A map a treasure hunt's clue was found on (D660).</summary>
public sealed class KeptClue
{
    /// <summary>Gets the clue, by its id in the client's points of interest.</summary>
    public int ClueId { get; init; }

    /// <summary>Gets the map.</summary>
    public long MapId { get; init; }
}
