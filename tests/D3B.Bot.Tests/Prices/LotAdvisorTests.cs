using System.Collections.Frozen;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;

namespace D3B.Bot.Tests.Prices;

/// <summary>Which lots on sale should follow the market (D756).</summary>
public sealed class LotAdvisorTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 31, 20, 0, 0, TimeSpan.Zero);

    // Ten objects at 100 on average, put on sale at 1,000 five days ago unless said.
    [Theory]
    [InlineData(800, 10, 5, 0, LotAdvice.Lower, 800, 16)]
    [InlineData(800, 10, 0, 0, LotAdvice.Wait, 800, 16)]
    [InlineData(960, 10, 5, 0, LotAdvice.Cheapest, 0, 0)]
    [InlineData(1_000, 10, 5, 0, LotAdvice.Cheapest, 0, 0)]
    [InlineData(0, 10, 5, 0, LotAdvice.Cheapest, 0, 0)]
    [InlineData(499, 10, 5, 0, LotAdvice.Abnormal, 499, 0)]
    [InlineData(800, 10, 5, 3, LotAdvice.Unread, 0, 0)]
    [InlineData(800, 7, 5, 0, LotAdvice.Unread, 0, 0)]
    public void ALotFollowsTheLowestPriceOnlyWhenItIsWorthTheTax(long lowest, int quantity, int daysOnSale, int daysRead, LotAdvice advice, long price, long tax)
    {
        var prices = new PriceSheet
        {
            Averages = new Dictionary<int, long> { [303] = 100 }.ToFrozenDictionary(),
            Market = new Dictionary<int, MarketPrice> { [303] = new(_now.AddDays(-daysRead), [0, lowest, 0, 0]) }.ToFrozenDictionary(),
        };

        Assert.Equal((advice, price, tax), LotAdvisor.Of(new KnownLot(1, 1, 291, 1_261, 303, quantity, 1_000, _now.AddDays(-daysOnSale) + KnownLot.Life, _now), prices, _now));
    }
}
