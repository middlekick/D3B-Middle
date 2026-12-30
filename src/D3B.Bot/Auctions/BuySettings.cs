using D3B.Bot.Settings;

namespace D3B.Bot.Auctions;

/// <summary>The buying activity's settings (D702).</summary>
public sealed class BuySettings : PurchaseSettings
{
    /// <summary>Gets or sets the items to buy, and how many of each.</summary>
    public IReadOnlyList<ItemAmount> Items { get; set; } = [];

    /// <summary>Gets or sets whether the journeys may take a zaap.</summary>
    public bool UseZaaps { get; set; } = true;
}
