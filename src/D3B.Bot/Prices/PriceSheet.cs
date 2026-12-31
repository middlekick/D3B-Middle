using System.Collections.Frozen;

namespace D3B.Bot.Prices;

/// <summary>What a game server's items are worth, as D3B knows it: the prices of one server never stand for another's (D736).</summary>
/// <remarks>The book gives the same sheet until something is learned of its server, so that whoever reckons with it tells by reference that it changed.</remarks>
public sealed class PriceSheet
{
    /// <summary>Gets the sheet of a server nothing is known of.</summary>
    public static PriceSheet Empty { get; } = new();

    /// <summary>Gets what each item is worth: the price read in the auction house, else the one others read there, else the game's average; empty while none is known.</summary>
    public FrozenDictionary<int, long> Prices { get; init; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the game's last average prices, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Averages { get; init; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets what each item was last read at in the auction house, by item.</summary>
    public FrozenDictionary<int, MarketPrice> Market { get; init; } = FrozenDictionary<int, MarketPrice>.Empty;

    /// <summary>Gets what others read in the auction house and agree on, by item.</summary>
    public FrozenDictionary<int, SharedPrice> Others { get; init; } = FrozenDictionary<int, SharedPrice>.Empty;

    /// <summary>Gets the day of <see cref="Averages"/>.</summary>
    public DateOnly? Day { get; init; }

    /// <summary>Gets the prices of the last day known before it, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Before { get; init; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the day of <see cref="Before"/>.</summary>
    public DateOnly? DayBefore { get; init; }

    /// <summary>Tells what an item was read at in the auction house, while that stands for its price.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The price, or <see langword="null"/> when it was never read, too long ago, or at an absurd price.</returns>
    public MarketPrice? MarketOf(int itemId)
    {
        return !Others.ContainsKey(itemId) && Market.GetValueOrDefault(itemId) is { Unit: { } unit } price && Prices.GetValueOrDefault(itemId) == unit ? price : null;
    }

    /// <summary>Tells what items are worth.</summary>
    /// <param name="items">How many of each, by item.</param>
    /// <returns>The kamas; an item of no known price counts for none.</returns>
    public long WorthOf(IEnumerable<KeyValuePair<int, long>> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return items.Sum(pair => pair.Value * Prices.GetValueOrDefault(pair.Key));
    }
}
