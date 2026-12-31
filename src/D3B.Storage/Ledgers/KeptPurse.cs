namespace D3B.Storage.Ledgers;

/// <summary>What a character's purse held when D3B last saw it (D741).</summary>
public sealed class KeptPurse
{
    /// <summary>Gets the character's account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets or sets the kamas.</summary>
    public long Kamas { get; set; }

    /// <summary>Gets or sets when.</summary>
    public DateTimeOffset At { get; set; }
}
