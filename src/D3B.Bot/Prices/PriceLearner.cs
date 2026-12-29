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

        if (direction is RelayDirection.FromServer && frame.IsRead && frame.Content is AveragePricesEvent { Prices.Count: > 0 } average)
            _prices.Learn(DateOnly.FromDateTime(_time.GetLocalNow().Date), PriceBook.Read(average));
    }
}
