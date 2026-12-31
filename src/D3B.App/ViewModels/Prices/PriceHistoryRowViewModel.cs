namespace D3B.App.ViewModels.Prices;

/// <summary>What a lot size of an item sold at lately (D755).</summary>
/// <param name="Lot">The size.</param>
/// <param name="Last">The last price read.</param>
/// <param name="Day">The mean over a day, and the least.</param>
/// <param name="Week">The same over a week.</param>
/// <param name="Month">The same over a month.</param>
internal sealed record PriceHistoryRowViewModel(string Lot, string Last, string Day, string Week, string Month);
