using D3B.Bot.Auctions;
using D3B.Bot.Stocks;

namespace D3B.Bot.Prices;

/// <summary>Says which lots on sale should have their price changed, which costs the tax again (D756). It changes none.</summary>
public static class LotAdvisor
{
    // A house's prices move within hours: past this, the last reading says nothing of a lot.
    private static readonly TimeSpan _fresh = TimeSpan.FromDays(2);

    // Most lots are sold the day they are put on sale: the history of 1,000 sales covers one to two days.
    private static readonly TimeSpan _leastWait = TimeSpan.FromDays(1);

    // Under this gap, in percent of its price, the tax and the trouble are not worth it.
    private const int LeastGap = 5;

    // As the sale judges a price (D642): under half the average, it is a mistake or a trap.
    private const int LeastShare = 50;

    /// <summary>Says what to do with a lot.</summary>
    /// <param name="lot">The lot.</param>
    /// <param name="prices">Its server's prices.</param>
    /// <param name="now">The time.</param>
    /// <returns>The advice, the lowest price of a lot of its size, and the tax to follow it; 0 when there is none to follow.</returns>
    public static (LotAdvice Advice, long Price, long Tax) Of(KnownLot lot, PriceSheet prices, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(lot);
        ArgumentNullException.ThrowIfNull(prices);

        var size = MarketPrice.Sizes.IndexOf(lot.Quantity);

        if (size < 0 || prices.Market.GetValueOrDefault(lot.ItemId) is not { } read || now - read.ReadAt > _fresh || read.Lots.Length <= size)
            return (LotAdvice.Unread, 0, 0);

        var lowest = read.Lots[size];

        if (lowest <= 0 || (lot.Price - lowest) * 100 < lot.Price * LeastGap)
            return (LotAdvice.Cheapest, 0, 0);

        if (lowest * 100 < prices.Averages.GetValueOrDefault(lot.ItemId) * lot.Quantity * LeastShare)
            return (LotAdvice.Abnormal, lowest, 0);

        return (now - lot.PutAt < _leastWait ? LotAdvice.Wait : LotAdvice.Lower, lowest, (long)Math.Ceiling(lowest * AuctionHouses.Tax));
    }
}
