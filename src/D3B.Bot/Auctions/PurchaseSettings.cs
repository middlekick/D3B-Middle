using D3B.Bot.Settings;

namespace D3B.Bot.Auctions;

/// <summary>What an activity may spend in the auction houses: nothing unless the profile says so, and never above its limits (D702).</summary>
public abstract class PurchaseSettings
{
    /// <summary>Gets or sets whether the activity may buy at all.</summary>
    public bool AllowPurchases { get; set; }

    /// <summary>Gets or sets the most the activity spends from its start to its end, in kamas.</summary>
    public int Budget { get; set; } = 100_000;

    /// <summary>Gets or sets the most one object is bought at, in percent of the game's average price; an item without one is bought only at a price of <see cref="MostPrices"/>.</summary>
    public int MostShare { get; set; } = 120;

    /// <summary>Gets or sets the most one object of an item is bought at, in kamas, in place of <see cref="MostShare"/>.</summary>
    public IReadOnlyList<ItemAmount> MostPrices { get; set; } = [];

    /// <summary>Tells the most one object of an item is bought at.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="average">The game's average price of the item; 0 for none.</param>
    /// <returns>The kamas, or <see langword="null"/> when nothing says what the item is worth.</returns>
    public long? LimitOf(int itemId, long average)
    {
        foreach (var price in MostPrices)
        {
            if (price.ItemId == itemId)
                return price.Amount;
        }

        return average > 0 ? Math.Max(1, average * MostShare / 100) : null;
    }
}
