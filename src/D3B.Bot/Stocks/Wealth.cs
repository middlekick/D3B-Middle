using System.Collections.Frozen;
using D3B.Bot.Prices;

namespace D3B.Bot.Stocks;

/// <summary>What the characters of one server own, at that server's prices (D748).</summary>
/// <remarks>
/// Two servers are never added: a kama of one buys nothing on the other. The guild's chest is not theirs, and is left out. An
/// item without a price is counted in <see cref="Unpriced"/>, never as worthless.
/// </remarks>
public sealed class Wealth
{
    /// <summary>Gets the server.</summary>
    public int ServerId { get; private init; }

    /// <summary>Gets the kamas of the purses, the banks and the haven bags.</summary>
    public long Kamas { get; private init; }

    /// <summary>Gets what the objects are worth, those on sale aside.</summary>
    public long Stocks { get; private init; }

    /// <summary>Gets what the lots on sale are worth, at the same prices rather than those asked.</summary>
    public long Lots { get; private init; }

    /// <summary>Gets what is asked for them.</summary>
    public long Asked { get; private init; }

    /// <summary>Gets the whole.</summary>
    public long Total => Kamas + Stocks + Lots;

    /// <summary>Gets how many of each item, those on sale among them.</summary>
    public FrozenDictionary<int, long> Items { get; private init; } = FrozenDictionary<int, long>.Empty;

    /// <summary>Gets how many items have no price.</summary>
    public int Unpriced { get; private init; }

    /// <summary>Gets the places counted.</summary>
    public IReadOnlyList<KnownStock> Places { get; private init; } = [];

    /// <summary>Reckons what a server's characters own.</summary>
    /// <param name="book">What each place holds.</param>
    /// <param name="serverId">The server.</param>
    /// <param name="prices">Its prices.</param>
    /// <returns>What they own.</returns>
    public static Wealth Of(StockBook book, int serverId, PriceSheet prices)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(prices);

        var places = book.Stocks.Values.Where(stock => stock.Key.ServerId == serverId && stock.Key.Place is not StockPlace.GuildChest).ToList();
        var lots = book.Lots.Values.Where(lot => lot.ServerId == serverId).ToList();
        var items = new Dictionary<int, long>();

        foreach (var (item, count) in places.SelectMany(place => place.Items))
            items[item] = items.GetValueOrDefault(item) + count;

        var stocks = prices.WorthOf(items);

        foreach (var lot in lots)
            items[lot.ItemId] = items.GetValueOrDefault(lot.ItemId) + lot.Quantity;

        return new Wealth
        {
            ServerId = serverId,
            Kamas = places.Sum(place => place.Kamas ?? 0),
            Stocks = stocks,
            Lots = prices.WorthOf(items) - stocks,
            Asked = lots.Sum(lot => lot.Price),
            Items = items.ToFrozenDictionary(),
            Unpriced = items.Keys.Count(item => !prices.Prices.ContainsKey(item)),
            Places = places,
        };
    }
}
