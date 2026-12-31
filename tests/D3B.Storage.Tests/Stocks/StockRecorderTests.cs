using System.Collections.Frozen;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage.Banks;
using D3B.Storage.Stocks;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Stocks;

/// <summary>What is owned, as the database keeps it (D746 to D748).</summary>
public sealed class StockRecorderTests : IDisposable
{
    private const int Here = 291;

    private static readonly DateTimeOffset _at = new(2026, 12, 31, 10, 5, 0, TimeSpan.Zero);
    private static readonly StockKey _bank = new(StockPlace.Bank, 1, Here);

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static KnownStock Holding(StockKey key, long? kamas, params (int Item, long Count)[] items)
    {
        return new KnownStock(key, items.ToFrozenDictionary(item => item.Item, item => item.Count), kamas, _at);
    }

    private static PriceSheet Prices(params (int Item, long Price)[] prices)
    {
        return new PriceSheet { Prices = prices.ToFrozenDictionary(price => price.Item, price => price.Price) };
    }

    [Fact]
    public async Task WhatIsOwnedIsKeptFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        var cancellation = TestContext.Current.CancellationToken;

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var (connection, bot) = await storage.Play.EnterAsync(300);
            var book = storage.Services.GetRequiredService<StockBook>();
            var recorder = storage.Services.GetRequiredService<StockRecorder>();

            connection.Server(new InventoryContentEvent
            {
                Kamas = 70,
                Objects =
                {
                    new InventoryObject { Item = new ObjectItem { Uid = 1, ItemId = 303, Quantity = 4 }, Position = InventoryItem.NotWorn },
                    new InventoryObject { Item = new ObjectItem { Uid = 2, ItemId = 468, Quantity = 1 }, Position = InventoryItem.Weapon },
                },
            });
            connection.Server(new InventoryWeightEvent { Weight = 1, MaxWeight = 1_000 });
            await bot.ProcessedAsync();
            book.Hold(Holding(_bank, 900, (303, 10)));
            book.Put(new KnownLot(1, 1, Here, 1_261, 303, 100, 500, _at, _at));
            book.Put(new KnownLot(1, 2, Here, 1_261, 303, 100, 500, _at, _at));
            await recorder.PollAsync(false, cancellation);
            book.Take(1, 2);
            await recorder.PollAsync(false, cancellation);
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<StockBook>();

        Assert.Equal((10, 900), (known.Stocks[_bank].Items[303], known.Stocks[_bank].Kamas));
        Assert.Equal([1], known.Lots.Values.Select(lot => lot.Uid));

        var carried = known.Stocks.Values.Where(stock => stock.Key.CharacterId == TestPlay.CharacterId).ToDictionary(stock => stock.Key.Place);

        Assert.Equal((70, 4, 1), (carried[StockPlace.Bags].Kamas, carried[StockPlace.Bags].Items[303], carried[StockPlace.Worn].Items[468]));
    }

    [Fact]
    public void ADaysChangeTellsThePricesPartFromWhatWasFoundAndWhatWasGained()
    {
        var book = new StockBook();
        var (first, second, third) = (new KeptWealth { Day = new(2026, 12, 30) }, new KeptWealth { Day = new(2026, 12, 31) }, new KeptWealth { Day = new(2027, 1, 1) });

        book.Hold(Holding(_bank, 1_000, (303, 10), (468, 2)));

        var old = Prices((303, 100));

        StockRecorder.Reckon(first, Wealth.Of(book, Here, old), old, null);
        Assert.Equal((2_000, null, null), (first.Total, first.Change, first.Gained));

        // Ash rose from 100 to 150, the other item has a price at last, the haven bag was opened, and 5 ashes were farmed.
        var now = Prices((303, 150), (468, 30));

        book.Hold(Holding(_bank, 1_200, (303, 15), (468, 2)));
        book.Hold(Holding(_bank with { Place = StockPlace.HavenBag }, 40, (468, 1)));
        StockRecorder.Reckon(second, Wealth.Of(book, Here, now), now, first);

        Assert.Equal((500, 60 + 70, 200 + 750), (second.PriceEffect, second.Found, second.Gained));
        Assert.Equal(second.Total - first.Total, second.PriceEffect + second.Found + second.Gained);

        // Nothing moved: nothing changed.
        StockRecorder.Reckon(third, Wealth.Of(book, Here, now), now, second);
        Assert.Equal((0, 0, 0, 0), (third.Change, third.PriceEffect, third.Found, third.Gained));
    }

    [Fact]
    public async Task TheBanksOfTwoServersAreToldApart()
    {
        var path = _directory.Combine("d3b.db");

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var ledger = storage.Services.GetRequiredService<BankLedger>();

            // One kept before the servers were told apart stands for any, until the account's bank is read.
            ledger.Seen(7, 0, Stored(1), _at);
            await storage.Services.GetRequiredService<BankRecorder>().WrittenAsync();
            Assert.True(ledger.TryGet(7, Here, out var any));
            Assert.Equal(1, any.Items[303]);
            ledger.Seen(7, Here, Stored(2), _at);
            ledger.Seen(7, 293, Stored(3), _at);
            await storage.Services.GetRequiredService<BankRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<BankLedger>();

        Assert.True(known.TryGet(7, Here, out var here));
        Assert.True(known.TryGet(7, 293, out var there));
        Assert.Equal((2, 3, false), (here.Items[303], there.Items[303], known.TryGet(7, 294, out _)));

        static OpenStorage Stored(int count)
        {
            return new OpenStorage(0) { Stacks = System.Collections.Immutable.ImmutableSortedDictionary<int, StorageItem>.Empty.Add(1, new StorageItem(1, 303, count)) };
        }
    }

    // D750: the order is the owner's, and a rule asked again takes the place of the former.
    [Fact]
    public async Task TheRulesAreKeptInTheirOrderFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        var bows = new StockRule(StockRuleKind.Reserve, 303, 0, Here, 0, 10, StockUse.Other, "Bows", _at);

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var rules = storage.Services.GetRequiredService<StockRuleBook>();

            Assert.True(await rules.AddAsync(bows));
            Assert.True(await rules.AddAsync(new StockRule(StockRuleKind.Protect, 468, 0, 0, 0, 0, StockUse.Other, null, _at)));
            Assert.True(await rules.AddAsync(bows with { Profile = "Shields" }));
            Assert.True(await rules.AddAsync(bows with { Quantity = 25 }));
            Assert.True(await rules.RaiseAsync(3));
        }

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var guard = storage.Services.GetRequiredService<StockGuard>();

            Assert.Equal([(1, "Shields", 10L), (2, null, 0L), (3, "Bows", 25L)], guard.Rules.Select(rule => (rule.Id, rule.Profile, rule.Quantity)));
            Assert.True(await storage.Services.GetRequiredService<StockRuleBook>().RemoveAsync(1));
            Assert.Equal([1, 2], guard.Rules.Select(rule => rule.Id));
        }
    }
}
