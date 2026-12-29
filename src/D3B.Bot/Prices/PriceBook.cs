using System.Collections.Frozen;
using D3B.Protocol.Game;

namespace D3B.Bot.Prices;

/// <summary>The items' average prices, as the server lists them each time a character enters the game, one list a day: one per host (D654).</summary>
/// <remarks>The list does not say its server: a player of two servers sees the prices of the last one entered.</remarks>
public sealed class PriceBook
{
    private readonly Lock _lock = new();
    private readonly SortedList<DateOnly, FrozenDictionary<int, long>> _days = [];

    /// <summary>Raised when a day's prices are learned, with the day. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<DateOnly>? Learned;

    /// <summary>Gets the last prices known, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Prices { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the day of <see cref="Prices"/>.</summary>
    public DateOnly? Day { get; private set; }

    /// <summary>Gets the prices of the last day known before it, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Before { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the day of <see cref="Before"/>.</summary>
    public DateOnly? DayBefore { get; private set; }

    /// <summary>Reads the list the server sent.</summary>
    /// <param name="average">The list.</param>
    /// <returns>The prices, by item, those of nothing left out.</returns>
    public static FrozenDictionary<int, long> Read(AveragePricesEvent average)
    {
        ArgumentNullException.ThrowIfNull(average);

        return average.Prices.Where(price => price.AveragePrice > 0).DistinctBy(price => price.ItemId).ToFrozenDictionary(price => price.ItemId, price => price.AveragePrice);
    }

    /// <summary>Learns a day's prices, in place of those learned earlier that day.</summary>
    /// <param name="day">The day.</param>
    /// <param name="prices">The prices, by item.</param>
    public void Learn(DateOnly day, FrozenDictionary<int, long> prices)
    {
        Remember(day, prices);
        Learned?.Invoke(day);
    }

    /// <summary>Takes back a day's prices, such as those the database kept, without raising <see cref="Learned"/>.</summary>
    /// <param name="day">The day.</param>
    /// <param name="prices">The prices, by item.</param>
    public void Remember(DateOnly day, FrozenDictionary<int, long> prices)
    {
        ArgumentNullException.ThrowIfNull(prices);

        lock (_lock)
        {
            _days[day] = prices;
            (Day, Prices) = (_days.Keys[^1], _days.Values[^1]);

            if (_days.Count > 1)
                (DayBefore, Before) = (_days.Keys[^2], _days.Values[^2]);
        }
    }

    /// <summary>Finds a day's prices.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The prices, by item, or <see langword="null"/> for a day none was learned.</returns>
    public FrozenDictionary<int, long>? Of(DateOnly day)
    {
        lock (_lock)
            return _days.GetValueOrDefault(day);
    }

    /// <summary>Tells what items are worth at the last prices.</summary>
    /// <param name="items">How many of each, by item.</param>
    /// <returns>The kamas; an item of no known price counts for none.</returns>
    public long WorthOf(IEnumerable<KeyValuePair<int, long>> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var prices = Prices;

        return items.Sum(pair => pair.Value * prices.GetValueOrDefault(pair.Key));
    }
}
