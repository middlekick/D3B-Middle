namespace D3B.Storage.Archmonsters;

/// <summary>Where and when an archmonster was last seen (D710).</summary>
public sealed class KeptArchmonster
{
    /// <summary>Gets the archmonster, by its id in the client's table.</summary>
    public int MonsterId { get; init; }

    /// <summary>Gets or sets the map.</summary>
    public long MapId { get; set; }

    /// <summary>Gets or sets when.</summary>
    public DateTimeOffset SeenAt { get; set; }

    /// <summary>Gets or sets the highest level of its group.</summary>
    public int GroupLevel { get; set; }

    /// <summary>Gets or sets how many monsters its group counted.</summary>
    public int GroupSize { get; set; }
}
