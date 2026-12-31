using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Prices;

/// <summary>What a session's loot is worth, the same wherever it is told: at the prices of its end and of its server (D736, D737).</summary>
/// <param name="Prices">The price of each item.</param>
/// <param name="Origin">Where the prices come from.</param>
internal sealed record RunWorth(IReadOnlyDictionary<int, long> Prices, WorthOrigin Origin)
{
    /// <summary>Finds the prices of a session.</summary>
    /// <param name="run">The session.</param>
    /// <param name="book">The prices known now, for a session kept without its own.</param>
    /// <returns>What its loot is reckoned with.</returns>
    public static RunWorth Of(RunRecord run, PriceBook? book)
    {
        return run.Prices is { } kept
            ? new RunWorth(kept, run.ArePricesRebuilt ? WorthOrigin.Rebuilt : WorthOrigin.Kept)
            : new RunWorth((book?.For(run.ServerId) ?? PriceSheet.Empty).Prices, run.ServerId is null ? WorthOrigin.UnknownServer : WorthOrigin.Today);
    }

    /// <summary>Tells what items are worth.</summary>
    /// <param name="items">How many of each, by item.</param>
    /// <returns>The kamas; an item of no known price counts for none.</returns>
    public long Of(IReadOnlyDictionary<int, long> items)
    {
        return items.Sum(pair => pair.Value * Prices.GetValueOrDefault(pair.Key));
    }

    /// <summary>Lists the items no price is known of, which their worth leaves out.</summary>
    /// <param name="items">How many of each, by item.</param>
    /// <returns>The items.</returns>
    public IEnumerable<int> Unpriced(IReadOnlyDictionary<int, long> items)
    {
        return items.Keys.Where(item => Prices.GetValueOrDefault(item) <= 0);
    }
}
