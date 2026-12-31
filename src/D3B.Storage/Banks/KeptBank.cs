namespace D3B.Storage.Banks;

/// <summary>What an account's bank held when a bot last read it, which a fight for items counts its goals in (D623).</summary>
public sealed class KeptBank
{
    /// <summary>Gets the account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the server, or 0 for a bank kept before the servers were told apart (D747).</summary>
    public int ServerId { get; init; }

    /// <summary>Gets or sets how many of each item it held, as a JSON object from the item's id to its count.</summary>
    public string Items { get; set; } = "{}";

    /// <summary>Gets or sets how many souls of each monster its filled soul stones held, as a JSON object from the monster's id to its count (D709).</summary>
    public string Souls { get; set; } = "{}";

    /// <summary>Gets or sets when a bot read it.</summary>
    public DateTimeOffset ReadAt { get; set; }
}
