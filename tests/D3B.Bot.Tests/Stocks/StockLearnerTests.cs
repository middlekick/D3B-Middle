using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Stocks;

/// <summary>What each place holds and what is on sale, as the captures order their messages (D746 to D748).</summary>
public sealed class StockLearnerTests : IAsyncDisposable
{
    private const int House = 1_261;

    private static readonly StockKey _bank = new(StockPlace.Bank, TestPlay.Key.AccountId, 0);
    private static readonly StockKey _haven = new(StockPlace.HavenBag, TestPlay.Key.AccountId, 0);

    private readonly StockBook _book = new();
    private readonly List<KamasOperation> _noted = [];
    private readonly TestPlay _play;

    public StockLearnerTests()
    {
        var kamas = new KamasBook();

        kamas.Noted += _noted.Add;
        _play = new TestPlay([new StockLearner(_book, TimeProvider.System, kamas)]);
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static InventoryObject Stack(int uid, int item, int quantity, params (InventorySource Source, int Quantity)[] places)
    {
        return new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = item, Quantity = quantity, Sources = { places.Select(place => new SourcedQuantity { Source = place.Source, Quantity = place.Quantity }) } }, Position = InventoryItem.NotWorn };
    }

    private static AuctionSaleOpenedEvent.Types.Lot Lot(int uid, int item, int quantity, long price, int left = 1_000)
    {
        return new AuctionSaleOpenedEvent.Types.Lot { SecondsLeft = left, Price = price, Item = new AuctionLotItem { Uid = uid, ItemId = item, Quantity = quantity } };
    }

    private static TextInformationEvent Sold(int item, int quantity, long price)
    {
        return new TextInformationEvent { TextId = 65, Type = TextInformationType.Message, Parameters = { $"{price}", $"{item}", $"{item}", $"{quantity}" } };
    }

    [Fact]
    public async Task EachStorageIsItsOwnPlaceAndFollowsWhatMovesInIt()
    {
        var (connection, _) = await _play.EnterAsync(301);

        connection.Server(new ExchangeStartedWithStorageEvent { Type = ExchangeType.Storage });
        connection.Server(new StorageContentEvent { Kamas = 900, Objects = { Stack(1, 303, 10), Stack(2, 303, 5), Stack(3, 468, 1) } });
        connection.Server(new StorageObjectUpdateEvent { Object = Stack(1, 303, 12) });
        connection.Server(new StorageObjectRemovedEvent { Uid = 3 });
        connection.Server(new StorageKamasUpdateEvent { Kamas = 700 });
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(new ExchangeStartedWithStorageEvent { Type = ExchangeType.HavenBag });
        connection.Server(new StorageContentEvent { Objects = { Stack(1, 468, 4) } });
        connection.Server(new ExchangeLeaveEvent());

        // Of no known kind: whose it is cannot be told.
        connection.Server(new ExchangeStartedWithStorageEvent { Type = ExchangeType.Value5 });
        connection.Server(new StorageContentEvent { Objects = { Stack(1, 999, 4) } });

        Assert.Equal(2, _book.Stocks.Count);
        Assert.Equal((17, false, 700), (_book.Stocks[_bank].Items[303], _book.Stocks[_bank].Items.ContainsKey(468), _book.Stocks[_bank].Kamas));
        Assert.Equal((4, 0), (_book.Stocks[_haven].Items[468], _book.Stocks[_haven].Kamas));
    }

    [Fact]
    public async Task AHouseListingTheBankTellsItAgainButNotItsKamas()
    {
        var (connection, _) = await _play.EnterAsync(301);

        _book.Hold(new KnownStock(_bank, System.Collections.Frozen.FrozenDictionary<int, long>.Empty, 900, DateTimeOffset.UnixEpoch));
        connection.Server(new InventoryContentEvent { Kamas = 5, Objects = { Stack(1, 303, 10, (InventorySource.Bags, 4), (InventorySource.Bank, 6)), Stack(2, 468, 3, (InventorySource.Bank, 3)) } });
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = 1, Quantity = 5 }, Sources = { new SourcedQuantity { Source = InventorySource.Bags, Quantity = 4 }, new SourcedQuantity { Source = InventorySource.Bank, Quantity = 1 } } });
        connection.Server(new ObjectDeletedEvent { Uid = 2 });

        Assert.Equal((1, false, 900), (_book.Stocks[_bank].Items[303], _book.Stocks[_bank].Items.ContainsKey(468), _book.Stocks[_bank].Kamas));

        // No object of the haven bag was listed: that says nothing of it.
        Assert.DoesNotContain(_haven, _book.Stocks);
    }

    [Fact]
    public async Task ALotSoldLeavesOnceAndPaysTheBank()
    {
        var (connection, _) = await _play.EnterAsync(301);

        _book.Hold(new KnownStock(_bank, System.Collections.Frozen.FrozenDictionary<int, long>.Empty, 100, DateTimeOffset.UnixEpoch));
        connection.Server(new AuctionSaleOpenedEvent { House = new AuctionHouse { Id = House }, Lots = { Lot(1, 303, 100, 500, 10), Lot(2, 303, 100, 500, 20), Lot(3, 468, 1, 80) } });
        connection.Server(new AuctionLotAddedEvent { SecondsLeft = 2_419_200, Price = 90, Item = new AuctionLotItem { Uid = 4, ItemId = 468, Quantity = 1 } });

        // Said by its id, then by its text: once.
        connection.Server(new AuctionLotGoneEvent { Uid = 1 });
        connection.Server(Sold(303, 100, 500));
        Assert.Equal([2, 3, 4], _book.Lots.Keys.Select(key => key.Uid).Order());
        connection.Server(new AuctionLotsRepricedEvent { Lots = { new AuctionLotsRepricedEvent.Types.Repriced { FormerUid = 3, Uid = 5, Price = 70, Quantity = 1, SecondsLeft = 2_419_200 } } });
        connection.Server(new ExchangeLeaveEvent());

        // The house closed, by its text alone.
        connection.Server(Sold(303, 100, 500));
        connection.Server(Sold(303, 100, 999));

        Assert.Equal([(4, 90), (5, 70L)], _book.Lots.Values.OrderBy(lot => lot.Uid).Select(lot => (lot.Uid, lot.Price)));
        Assert.Equal(100 + 500 + 500 + 999, _book.Stocks[_bank].Kamas);

        // Another character of the account, on another server, is shown the same lots: they stay where they were first seen.
        _book.List(TestPlay.Key.AccountId, House, [_book.Lots[(TestPlay.Key.AccountId, 5)] with { ServerId = 293 }]);
        Assert.Equal([(5, 0)], _book.Lots.Values.Select(lot => (lot.Uid, lot.ServerId)));
    }

    [Fact]
    public void WealthLeavesOutTheGuildsChestAndCountsAsideWhatHasNoPrice()
    {
        var items = System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<int, long> { [303] = 10, [999] = 2 });
        var prices = new PriceSheet { Prices = System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<int, long> { [303] = 7 }) };

        _book.Hold(new KnownStock(_bank, items, 100, DateTimeOffset.UnixEpoch));
        _book.Hold(new KnownStock(_bank with { Place = StockPlace.GuildChest }, items, 1_000, DateTimeOffset.UnixEpoch));
        _book.Hold(new KnownStock(_bank with { ServerId = 293 }, items, 5_000, DateTimeOffset.UnixEpoch));
        _book.Put(new KnownLot(1, 1, 0, House, 303, 100, 9_999, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch));

        var wealth = Wealth.Of(_book, 0, prices);

        Assert.Equal((100, 70, 700, 9_999, 870, 1), (wealth.Kamas, wealth.Stocks, wealth.Lots, wealth.Asked, wealth.Total, wealth.Unpriced));
    }

    // D754: its time over and no sale told, a lot no longer listed came back; one gone before its time was taken back by hand.
    [Fact]
    public async Task ALotGoneOnceItsTimeIsOverCameBackUnsold()
    {
        var (connection, _) = await _play.EnterAsync(301);
        var now = DateTimeOffset.UtcNow;

        _book.Put(new KnownLot(TestPlay.AccountId, 1, 0, House, 303, 10, 500, now.AddHours(-1), now.AddDays(-9)));
        _book.Put(new KnownLot(TestPlay.AccountId, 2, 0, House, 303, 10, 500, now.AddHours(9), now.AddDays(-9)));
        _book.Put(new KnownLot(TestPlay.AccountId, 3, 0, House + 1, 303, 10, 500, now.AddHours(-1), now.AddDays(-9)));
        connection.Server(new AuctionSaleOpenedEvent { House = new AuctionHouse { Id = House }, Lots = { Lot(4, 303, 1, 60) } });

        var unsold = Assert.Single(_noted);

        Assert.Equal((KamasNature.Unsold, 0, 303, 10, false, TestPlay.CharacterId), (unsold.Nature, unsold.Amount, unsold.ItemId!.Value, unsold.Quantity, unsold.IsSeen, unsold.Character.CharacterId));
    }
}
