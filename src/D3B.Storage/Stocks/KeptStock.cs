using D3B.Bot.Stocks;

namespace D3B.Storage.Stocks;

/// <summary>What a place held when it was last seen (D747).</summary>
public sealed class KeptStock
{
    /// <summary>Gets the place.</summary>
    public StockPlace Place { get; init; }

    /// <summary>Gets the account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the game server.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the character, or 0 for a place its account's characters share.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets or sets how many of each item, as a JSON object from the item's id to its count.</summary>
    public string Items { get; set; } = "{}";

    /// <summary>Gets or sets the kamas it held, when known.</summary>
    public long? Kamas { get; set; }

    /// <summary>Gets or sets when it was seen.</summary>
    public DateTimeOffset ReadAt { get; set; }
}
