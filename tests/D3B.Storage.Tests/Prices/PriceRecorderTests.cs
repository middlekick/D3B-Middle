using System.Collections.Frozen;
using D3B.Bot.Prices;
using D3B.Data.Tests;
using D3B.Storage.Prices;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Prices;

public sealed class PriceRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static FrozenDictionary<int, long> Prices(params (int ItemId, long Price)[] prices)
    {
        return prices.ToFrozenDictionary(price => price.ItemId, price => price.Price);
    }

    [Fact]
    public async Task ThePricesOfADayAreComparedWithThoseOfTheDayBeforeFromOneRunToTheNextAndTheOldestGo()
    {
        var path = _directory.Combine("d3b.db");
        var today = new DateOnly(2026, 12, 29);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var prices = first.Services.GetRequiredService<PriceBook>();
            var recorder = first.Services.GetRequiredService<PriceRecorder>();

            prices.Learn(today.AddDays(-PriceRecorder.MostDays - 5), Prices((303, 1)));
            prices.Learn(today.AddDays(-2), Prices((303, 100), (473, 40)));
            await recorder.WrittenAsync();
            prices.Learn(today, Prices((303, 110)));

            // Later the same day: the last list stands.
            prices.Learn(today, Prices((303, 120)));
            prices.Learn(today.AddDays(-1), Prices((303, 7)), 401);
            prices.NoteMarket(473, new MarketPrice(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero), [50, 450, 0, 0]));
            prices.SettleMarket();
            await recorder.WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<PriceBook>();

        Assert.Equal((today, today.AddDays(-2)), (known.Day!.Value, known.DayBefore!.Value));
        Assert.Equal((120, 100), (known.Prices[303], known.Before[303]));
        Assert.Equal(7, known.Of(today.AddDays(-1), 401)![303]);
        Assert.Null(known.Of(today.AddDays(-PriceRecorder.MostDays - 5)));

        // What was read in the auction house is kept too: 45 each by ten.
        Assert.Equal([50, 450, 0, 0], known.Market[473].Lots);
        Assert.Equal(360 + (9 * 45), known.WorthOf(new Dictionary<int, long> { [303] = 3, [473] = 9 }));
    }

    // D755: the hour's last reading stands, a day keeps one past a month, and nothing is kept past three.
    [Fact]
    public async Task WhatTheHousesShowedIsKeptByTheHourThenByTheDay()
    {
        var path = _directory.Combine("d3b.db");
        DateTimeOffset now;

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var prices = first.Services.GetRequiredService<PriceBook>();

            now = new DateTimeOffset(first.Play.Time.GetLocalNow().Date.AddHours(12), first.Play.Time.GetLocalNow().Offset);

            foreach (var (days, hours, price) in new[] { (0, 0, 10), (0, 0.5, 11), (0, 2, 12), (-40, 0, 20), (-40, 3, 21), (-100, 0, 30) })
            {
                prices.NoteMarket(473, new MarketPrice(now.AddDays(days).AddHours(hours), [price, 0, 0, 0]), 291);
                prices.SettleMarket();
                await first.Services.GetRequiredService<PriceRecorder>().WrittenAsync();
            }
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var history = await next.Services.GetRequiredService<PriceHistory>().OfAsync(291, 473, TestContext.Current.CancellationToken);

        Assert.Equal([21, 11, 12], history.Select(read => read.Lots[0]));
        Assert.Equal(now.DateTime.AddHours(2), history[^1].At);
        Assert.Empty(await next.Services.GetRequiredService<PriceHistory>().OfAsync(0, 473, TestContext.Current.CancellationToken));
    }
}
