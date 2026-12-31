namespace D3B.Storage.Prices;

/// <summary>The items' average prices of a day, which the prices' tab compares with the next (D654).</summary>
public sealed class KeptPrices
{
    /// <summary>Gets the game server, 0 for one D3B did not see chosen (D719).</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the day, by the computer's clock.</summary>
    public DateOnly Day { get; init; }

    /// <summary>Gets or sets the prices, as a JSON object from the item's id to its price.</summary>
    public string Items { get; set; } = "{}";
}
