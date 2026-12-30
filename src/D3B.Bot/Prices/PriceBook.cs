using System.Collections.Frozen;
using D3B.Bot.Auctions;
using D3B.Protocol.Game;

namespace D3B.Bot.Prices;

/// <summary>
/// The items' prices: the averages the server lists each time a character enters the game, one list a day (D654), and what the
/// auction house truly sold at, as it was last read there (D694). One per host.
/// </summary>
/// <remarks>The list does not say its server: a player of two servers sees the prices of the last one entered.</remarks>
public sealed class PriceBook
{
    /// <summary>How long a price read in the auction house stands for the item's, in days, before the average does again.</summary>
    public const int MarketDays = 7;

    private readonly Lock _lock = new();
    private readonly Dictionary<int, MarketPrice> _reading = [];
    private readonly SortedList<DateOnly, FrozenDictionary<int, long>> _days = [];

    /// <summary>Raised when a day's prices are learned, with the day. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<DateOnly>? Learned;

    /// <summary>Raised when prices read in the auction house are settled, with them, by item. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<IReadOnlyDictionary<int, MarketPrice>>? MarketLearned;

    /// <summary>Gets what each item is worth: the price read in the auction house, else the game's average; empty while none is known.</summary>
    public FrozenDictionary<int, long> Prices { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the game's last average prices, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Averages { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets what each item was last read at in the auction house, by item.</summary>
    public FrozenDictionary<int, MarketPrice> Market { get; private set; } = FrozenDictionary<int, MarketPrice>.Empty;

    /// <summary>Gets the day of <see cref="Averages"/>.</summary>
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
            (Day, Averages) = (_days.Keys[^1], _days.Values[^1]);

            if (_days.Count > 1)
                (DayBefore, Before) = (_days.Keys[^2], _days.Values[^2]);

            Weigh();
        }
    }

    /// <summary>Notes what an item sells at in the auction house; <see cref="SettleMarket"/> then makes the prices of it.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="price">The price read.</param>
    public void NoteMarket(int itemId, MarketPrice price)
    {
        lock (_lock)
            _reading[itemId] = price;
    }

    /// <summary>Makes the prices of those noted since the last time, all at once: whoever shows them reckons again each time they change.</summary>
    public void SettleMarket()
    {
        Dictionary<int, MarketPrice> read;

        lock (_lock)
        {
            if (_reading.Count is 0)
                return;

            read = new Dictionary<int, MarketPrice>(_reading);
            _reading.Clear();
        }

        RememberMarket(read);
        MarketLearned?.Invoke(read);
    }

    /// <summary>Takes back prices read in the auction house, such as those the database kept, without raising <see cref="MarketLearned"/>.</summary>
    /// <param name="read">The prices, by item.</param>
    public void RememberMarket(IReadOnlyDictionary<int, MarketPrice> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        lock (_lock)
        {
            var market = Market.ToDictionary();

            foreach (var (itemId, price) in read)
                market[itemId] = price;

            Market = market.ToFrozenDictionary();
            Weigh();
        }
    }

    /// <summary>Tells when an item was last read in the auction house, settled or not.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>When, or <see langword="null"/> if it never was.</returns>
    public DateTimeOffset? ReadAt(int itemId)
    {
        lock (_lock)
            return (_reading.GetValueOrDefault(itemId) ?? Market.GetValueOrDefault(itemId))?.ReadAt;
    }

    /// <summary>Tells what an item was read at in the auction house, while that stands for its price.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The price, or <see langword="null"/> when it was never read, too long ago, or at an absurd price.</returns>
    public MarketPrice? MarketOf(int itemId)
    {
        return Market.GetValueOrDefault(itemId) is { Unit: { } unit } price && Prices.GetValueOrDefault(itemId) == unit ? price : null;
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

    // As old as the last thing learned makes them: the averages come at each entry in the game, so that no clock is asked. A price
    // over ten times the average is one nobody buys at, as the sale judges it.
    private void Weigh()
    {
        if (Market.Count is 0)
        {
            Prices = Averages;

            return;
        }

        var latest = Market.Values.Max(price => price.ReadAt);

        if (Day is { } day && new DateTimeOffset(day, TimeOnly.MinValue, latest.Offset) is var learned && learned > latest)
            latest = learned;

        var prices = Averages.ToDictionary();

        foreach (var (itemId, price) in Market)
        {
            if (price.Unit is { } unit && latest - price.ReadAt < TimeSpan.FromDays(MarketDays) && (!Averages.TryGetValue(itemId, out var average) || unit <= average * SellActivity.MostTimesAverage))
                prices[itemId] = unit;
        }

        Prices = prices.ToFrozenDictionary();
    }
}
