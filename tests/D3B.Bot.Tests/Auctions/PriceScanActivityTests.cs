using System.Collections.Frozen;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Prices;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.Auctions;

public sealed class PriceScanActivityTests
{
    private const int HouseInstanceId = 8_758;

    [Fact]
    public async Task EveryItemOnSaleIsReadTheDearestFirstButThoseReadLatelyAndTheHouseIsLeft()
    {
        var prices = new PriceBook();

        await using var play = new TestPlay([new PriceLearner(prices, TimeProvider.System)]);
        var (connection, bot) = await play.EnterAsync(301, TestPlay.InsideMapId);
        var place = TestPlay.Information(301, TestPlay.InsideMapId);

        place.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.ChestElementId,
            InteractiveId = AuctionHouses.InteractiveOf(AuctionHouseKind.Resources),
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = AuctionHouses.SkillId, InstanceId = HouseInstanceId } },
        });
        connection.Server(place);
        await bot.ProcessedAsync();

        prices.Learn(new DateOnly(2026, 12, 29), new Dictionary<int, long> { [TestPlay.Ash] = 10, [TestPlay.Chestnut] = 300 }.ToFrozenDictionary());
        prices.NoteMarket(TestPlay.VitalityRune, new MarketPrice(play.Time.GetUtcNow(), [5, 0, 0, 0]));

        var scan = new PriceScanActivity(new PriceScanSettings { Houses = [AuctionHouseKind.Resources] }, play.Tables, prices);
        var run = bot.StartActivity(scan);
        var sent = 0;

        async Task<IMessage> NextAsync()
        {
            return await TestWalks.SentAsync(play, connection, ++sent);
        }

        Assert.IsType<InteractiveUseRequest>(await NextAsync());
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = AuctionHouses.SkillId });
        connection.Server(new AuctionHouseOpenedEvent { House = new AuctionHouse { MaxLevel = 200, NpcActorId = -1, ItemTypeIds = { TestPlay.WoodType }, LotSizes = { 1, 10, 100, 1_000 } } });

        Assert.Equal(new AuctionTypeRequest { ItemTypeId = TestPlay.WoodType, IsOpen = true }, await NextAsync());
        connection.Server(new AuctionTypeEvent { ItemTypeId = TestPlay.WoodType, ItemIds = { TestPlay.Ash, TestPlay.VitalityRune, TestPlay.Chestnut } });

        Assert.Equal(new AuctionOffersRequest { ItemId = TestPlay.Chestnut, IsOpen = true }, await NextAsync());
        connection.Server(new AuctionOffersEvent { ItemId = TestPlay.Chestnut, Offers = { new AuctionOffersEvent.Types.Offer { Prices = { 310, 0, 0, 0 } }, new AuctionOffersEvent.Types.Offer { Prices = { 290, 0, 0, 0 } } } });

        // The row open is closed as the next one opens; its own answer holds no offer.
        Assert.Equal(new AuctionOffersRequest { ItemId = TestPlay.Chestnut }, await NextAsync());
        connection.Server(new AuctionOffersEvent { ItemId = TestPlay.Chestnut });
        Assert.Equal(new AuctionOffersRequest { ItemId = TestPlay.Ash, IsOpen = true }, await NextAsync());
        connection.Server(new AuctionOffersEvent { ItemId = TestPlay.Ash, Offers = { new AuctionOffersEvent.Types.Offer { Prices = { 9, 85, 0, 0 } } } });

        Assert.Equal(new DialogLeaveRequest(), await NextAsync());
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(sent, connection.Sent.Count);

        // The price book learned from what the server showed: 85 for ten.
        Assert.Equal((290, 8), (prices.Prices[TestPlay.Chestnut], prices.Prices[TestPlay.Ash]));
        Assert.Equal([2], scan.Report!.Doing.Values.Select(value => value.Id));
    }
}
