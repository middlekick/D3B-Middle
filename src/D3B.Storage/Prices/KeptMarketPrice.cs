namespace D3B.Storage.Prices;

/// <summary>What an item was last read at in the auction house, as the database keeps it (D694).</summary>
public sealed class KeptMarketPrice
{
    /// <summary>Gets the game server, 0 for one D3B did not see chosen (D719).</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets or sets when it was read.</summary>
    public DateTimeOffset ReadAt { get; set; }

    /// <summary>Gets or sets the lowest price of a whole lot of each size, in the sizes' order, apart by a comma.</summary>
    public string Lots { get; set; } = "";
}
