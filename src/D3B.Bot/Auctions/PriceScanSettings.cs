namespace D3B.Bot.Auctions;

/// <summary>The settings of the reading of the auction houses' prices: which houses, and which of their items (D694).</summary>
public sealed class PriceScanSettings
{
    /// <summary>Gets or sets the houses read.</summary>
    public IReadOnlyList<AuctionHouseKind> Houses { get; set; } = [AuctionHouseKind.Resources, AuctionHouseKind.Consumables, AuctionHouseKind.Runes];

    /// <summary>Gets or sets the only types of items read, by their ids; empty for all the houses take.</summary>
    public IReadOnlyList<int> Types { get; set; } = [];

    /// <summary>Gets or sets the lowest level of the items read.</summary>
    public int LeastLevel { get; set; } = 1;

    /// <summary>Gets or sets the highest level of the items read.</summary>
    public int MostLevel { get; set; } = 200;

    /// <summary>Gets or sets the least average price of the items read, in kamas; 0 for any. An item of no average price is read.</summary>
    public int LeastAverage { get; set; }

    /// <summary>Gets or sets how long a price read is not read again, in hours; a reading stopped goes on from there.</summary>
    public int FreshHours { get; set; } = 12;

    /// <summary>Gets or sets whether the journeys to the houses may teleport to a zaap.</summary>
    public bool UseZaaps { get; set; } = true;
}
