using System.Collections.Frozen;
using D3B.Bot.Auctions;
using D3B.Protocol.Game;

namespace D3B.Bot.Prices;

/// <summary>
/// The items' prices: the averages the server lists each time a character enters the game, one list a day (D654), and what the
/// auction house truly sold at, as it was last read there (D694), then what others read there (D720). One per host.
/// </summary>
/// <remarks>
/// Each game server has its own prices (D719). Those shown are the last server's entered: a player of two servers at once
/// sees one's. Server 0 stands for one D3B did not see chosen, and for what was kept before servers were told apart.
/// </remarks>
public sealed class PriceBook
{
    /// <summary>How long a price read in the auction house stands for the item's, in days, before the average does again.</summary>
    public const int MarketDays = 7;

    private readonly Lock _lock = new();
    private readonly Dictionary<int, Shelf> _shelves = [];

    /// <summary>Raised when a day's prices are learned, with the server and the day. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<int, DateOnly>? Learned;

    /// <summary>Raised when prices read in the auction house are settled, with the server and them, by item. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<int, IReadOnlyDictionary<int, MarketPrice>>? MarketLearned;

    /// <summary>Gets the prices others read, which stand where the player read none.</summary>
    public SharedBook Shared { get; } = new();

    /// <summary>Gets the server whose prices show.</summary>
    public int Server { get; private set; }

    /// <summary>Gets what each item is worth: the price read in the auction house, else the one others read there, else the game's average; empty while none is known.</summary>
    public FrozenDictionary<int, long> Prices { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the game's last average prices, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Averages { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets what each item was last read at in the auction house, by item.</summary>
    public FrozenDictionary<int, MarketPrice> Market { get; private set; } = FrozenDictionary<int, MarketPrice>.Empty;

    /// <summary>Gets what others read in the auction house and agree on, by item.</summary>
    public FrozenDictionary<int, SharedPrice> Others { get; private set; } = FrozenDictionary<int, SharedPrice>.Empty;

    /// <summary>Gets the day of <see cref="Averages"/>.</summary>
    public DateOnly? Day { get; private set; }

    /// <summary>Gets the prices of the last day known before it, by item; empty while none is.</summary>
    public FrozenDictionary<int, long> Before { get; private set; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets the day of <see cref="Before"/>.</summary>
    public DateOnly? DayBefore { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="PriceBook"/> class.</summary>
    public PriceBook()
    {
        Shared.Changed += () =>
        {
            lock (_lock)
                Show();
        };
    }

    /// <summary>Reads the list the server sent.</summary>
    /// <param name="average">The list.</param>
    /// <returns>The prices, by item, those of nothing left out.</returns>
    public static FrozenDictionary<int, long> Read(AveragePricesEvent average)
    {
        ArgumentNullException.ThrowIfNull(average);

        return average.Prices.Where(price => price.AveragePrice > 0).DistinctBy(price => price.ItemId).ToFrozenDictionary(price => price.ItemId, price => price.AveragePrice);
    }

    /// <summary>Learns a server's prices of a day, in place of those learned earlier that day, and shows that server's.</summary>
    /// <param name="day">The day.</param>
    /// <param name="prices">The prices, by item.</param>
    /// <param name="server">The server.</param>
    public void Learn(DateOnly day, FrozenDictionary<int, long> prices, int server = 0)
    {
        lock (_lock)
            Server = server;

        Remember(day, prices, server);
        Learned?.Invoke(server, day);
    }

    /// <summary>Takes back a day's prices, such as those the database kept, without raising <see cref="Learned"/>; the server of the last day shows.</summary>
    /// <param name="day">The day.</param>
    /// <param name="prices">The prices, by item.</param>
    /// <param name="server">The server.</param>
    public void Remember(DateOnly day, FrozenDictionary<int, long> prices, int server = 0)
    {
        ArgumentNullException.ThrowIfNull(prices);

        lock (_lock)
        {
            if (Day is null || day > Day)
                Server = server;

            ShelfOf(server).Days[day] = prices;
            Show();
        }
    }

    /// <summary>Notes what an item sells at in the auction house; <see cref="SettleMarket"/> then makes the prices of it.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="price">The price read.</param>
    /// <param name="server">The server it was read on.</param>
    public void NoteMarket(int itemId, MarketPrice price, int server = 0)
    {
        lock (_lock)
            ShelfOf(server).Reading[itemId] = price;
    }

    /// <summary>Makes the prices of those noted since the last time, all at once: whoever shows them reckons again each time they change.</summary>
    public void SettleMarket()
    {
        List<(int Server, Dictionary<int, MarketPrice> Read)> settled;

        lock (_lock)
        {
            settled = [.. _shelves.Where(shelf => shelf.Value.Reading.Count > 0).Select(shelf => (shelf.Key, new Dictionary<int, MarketPrice>(shelf.Value.Reading)))];

            foreach (var (server, _) in settled)
                _shelves[server].Reading.Clear();
        }

        foreach (var (server, read) in settled)
        {
            RememberMarket(read, server);
            MarketLearned?.Invoke(server, read);
        }
    }

    /// <summary>Takes back prices read in the auction house, such as those the database kept, without raising <see cref="MarketLearned"/>.</summary>
    /// <param name="read">The prices, by item.</param>
    /// <param name="server">The server they were read on.</param>
    public void RememberMarket(IReadOnlyDictionary<int, MarketPrice> read, int server = 0)
    {
        ArgumentNullException.ThrowIfNull(read);

        lock (_lock)
        {
            var shelf = ShelfOf(server);
            var market = shelf.Market.ToDictionary();

            foreach (var (itemId, price) in read)
                market[itemId] = price;

            shelf.Market = market.ToFrozenDictionary();
            Show();
        }
    }

    /// <summary>Tells when an item was last read in the auction house, settled or not.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>When, or <see langword="null"/> if it never was.</returns>
    public DateTimeOffset? ReadAt(int itemId)
    {
        lock (_lock)
            return (ShelfOf(Server).Reading.GetValueOrDefault(itemId) ?? Market.GetValueOrDefault(itemId))?.ReadAt;
    }

    /// <summary>Tells what an item was read at in the auction house, while that stands for its price.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The price, or <see langword="null"/> when it was never read, too long ago, or at an absurd price.</returns>
    public MarketPrice? MarketOf(int itemId)
    {
        return !Others.ContainsKey(itemId) && Market.GetValueOrDefault(itemId) is { Unit: { } unit } price && Prices.GetValueOrDefault(itemId) == unit ? price : null;
    }

    /// <summary>Finds a server's prices of a day.</summary>
    /// <param name="day">The day.</param>
    /// <param name="server">The server.</param>
    /// <returns>The prices, by item, or <see langword="null"/> for a day none was learned.</returns>
    public FrozenDictionary<int, long>? Of(DateOnly day, int server = 0)
    {
        lock (_lock)
            return ShelfOf(server).Days.GetValueOrDefault(day);
    }

    /// <summary>Lists what the player read in the auction houses of each known server, to give to others.</summary>
    /// <returns>The readings; none of a server D3B did not see chosen.</returns>
    public IReadOnlyList<(int Server, int ItemId, MarketPrice Price)> Readings()
    {
        lock (_lock)
            return [.. _shelves.Where(shelf => shelf.Key is not 0).SelectMany(shelf => shelf.Value.Market.Select(read => (shelf.Key, read.Key, read.Value)))];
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

    private Shelf ShelfOf(int server)
    {
        if (!_shelves.TryGetValue(server, out var shelf))
            _shelves[server] = shelf = new Shelf();

        return shelf;
    }

    // As old as the last thing learned makes them: the averages come at each entry in the game, so that no clock is asked. A price
    // over ten times the average is one nobody buys at, as the sale judges it.
    private void Show()
    {
        var shelf = ShelfOf(Server);
        var days = shelf.Days;

        (Day, Averages) = days.Count > 0 ? (days.Keys[^1], days.Values[^1]) : ((DateOnly?)null, FrozenDictionary<int, long>.Empty);
        (DayBefore, Before) = days.Count > 1 ? (days.Keys[^2], days.Values[^2]) : ((DateOnly?)null, FrozenDictionary<int, long>.Empty);

        // What was read before servers were told apart still says something, for the days it stands.
        Market = Server is 0 || ShelfOf(0).Market.Count is 0
            ? shelf.Market
            : ShelfOf(0).Market.Where(read => !shelf.Market.ContainsKey(read.Key)).Concat(shelf.Market).ToFrozenDictionary();

        var latest = Market.Values.Select(price => price.ReadAt).Append(Shared.Latest).Max();

        if (Day is { } day && new DateTimeOffset(day, TimeOnly.MinValue, latest.Offset) is var learned && learned > latest)
            latest = learned;

        var prices = Averages.ToDictionary();
        var others = Shared.PricesOf(Server, latest, Averages);

        foreach (var (itemId, price) in Market)
        {
            if (price.Unit is { } unit && latest - price.ReadAt < TimeSpan.FromDays(MarketDays) && (!Averages.TryGetValue(itemId, out var average) || unit <= average * SellActivity.MostTimesAverage))
            {
                prices[itemId] = unit;
                others.Remove(itemId);
            }
        }

        foreach (var (itemId, price) in others)
            prices[itemId] = price.Unit;

        Others = others.ToFrozenDictionary();
        Prices = prices.ToFrozenDictionary();
    }

    // What is known of a server.
    private sealed class Shelf
    {
        public Dictionary<int, MarketPrice> Reading { get; } = [];

        public SortedList<DateOnly, FrozenDictionary<int, long>> Days { get; } = [];

        public FrozenDictionary<int, MarketPrice> Market { get; set; } = FrozenDictionary<int, MarketPrice>.Empty;
    }
}
