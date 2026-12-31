using System.Collections.Immutable;
using D3B.Bot.Network;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;

namespace D3B.Bot.Prices;

/// <summary>Learns the average prices from every session, whether its character plays or not (D654).</summary>
internal sealed class PriceLearner : IGameObserver
{
    private readonly PriceBook _prices;
    private readonly TimeProvider _time;

    public PriceLearner(PriceBook prices, TimeProvider time)
    {
        _prices = prices;
        _time = time;
    }

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (direction is not RelayDirection.FromServer || !frame.IsRead)
            return;

        ArgumentNullException.ThrowIfNull(session);

        var server = session.Account?.ServerId ?? 0;

        switch (frame.Content)
        {
            case AveragePricesEvent { Prices.Count: > 0 } average:
                _prices.Learn(DateOnly.FromDateTime(_time.GetLocalNow().Date), PriceBook.Read(average), server);
                break;
            case AuctionOffersEvent { Offers.Count: > 0 } offers:
                Note(offers.ItemId, [.. MarketPrice.Sizes.Select((_, size) => offers.Offers.Select(offer => offer.Prices.ElementAtOrDefault(size)).Where(price => price > 0).DefaultIfEmpty().Min())], server);
                break;
            case AuctionPricesEvent { Lowest: { } lowest } asked:
                Note(asked.ItemId, [.. MarketPrice.Sizes.Select((_, size) => lowest.Prices.ElementAtOrDefault(size))], server);
                break;
            // Once a type is gone through, or the house left.
            case AuctionTypeEvent or ExchangeLeaveEvent:
                _prices.SettleMarket();
                break;
        }
    }

    private void Note(int itemId, ImmutableArray<long> lots, int server)
    {
        _prices.NoteMarket(itemId, new MarketPrice(_time.GetLocalNow(), lots), server);
    }
}
