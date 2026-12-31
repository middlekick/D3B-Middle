namespace D3B.Storage.Prices;

/// <summary>What an item was read at in the auction house in an hour, of which the prices' history is made (D755).</summary>
/// <remarks>Kept by the hour of the computer's clock, the last reading of it standing; past <see cref="PriceRecorder.MostDays"/> days, one a day is left.</remarks>
public sealed class KeptMarketReading
{
    /// <summary>Gets the game server.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets the day, by the computer's clock.</summary>
    public DateOnly Day { get; init; }

    /// <summary>Gets the hour of the day.</summary>
    public int Hour { get; init; }

    /// <summary>Gets or sets the lowest price of a whole lot of each size, in the sizes' order, apart by a comma.</summary>
    public string Lots { get; set; } = "";
}
