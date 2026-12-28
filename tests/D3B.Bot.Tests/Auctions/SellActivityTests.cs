using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Auctions;

public sealed class SellActivityTests
{
    private const int HouseInstanceId = 8_758;
    private const int BreadType = 33;

    private static readonly InteractiveUseRequest _use = new() { ElementId = TestPlay.ChestElementId, SkillInstanceId = HouseInstanceId };

    private static InventoryObject Stack(int uid, int itemId, int quantity)
    {
        return new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = itemId, Quantity = quantity }, Position = InventoryItem.NotWorn };
    }

    /// <summary>The map a house stands on, its element as the server names it.</summary>
    private static MapInformationEvent House(AuctionHouseKind kind)
    {
        var information = TestPlay.Information(301, TestPlay.InsideMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.ChestElementId,
            InteractiveId = AuctionHouses.InteractiveOf(kind),
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = AuctionHouses.SkillId, InstanceId = HouseInstanceId } },
        });

        return information;
    }

    private static async Task<(TestConnection Connection, BotActor Bot)> ByTheHouseAsync(TestPlay play, params InventoryObject[] carried)
    {
        var (connection, bot) = await play.EnterAsync(301, TestPlay.InsideMapId);

        connection.Server(House(AuctionHouseKind.Resources));
        connection.Server(new InventoryContentEvent { Kamas = 1_000, Objects = { carried } });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    /// <summary>The house opened to buy, then turned to sell, as the owner's capture of 2026-12-28 orders the events, the client leaving by itself meanwhile (D81).</summary>
    private static async Task OpenAsync(TestPlay play, TestConnection connection, int sent, int maxLevel = 200)
    {
        var house = new AuctionHouse { MaxLevel = maxLevel, NpcActorId = -1, ItemTypeIds = { TestPlay.WoodType, BreadType }, LotSizes = { 1, 10, 100, 1_000 } };

        Assert.Equal(_use, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = AuctionHouses.SkillId });
        connection.Server(new AuctionHouseOpenedEvent { House = house });

        Assert.Equal(new NpcActionRequest { Action = AuctionHouses.SellAction, MapId = TestPlay.InsideMapId, NpcActorId = -1 }, await TestWalks.SentAsync(play, connection, sent + 1));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });
        connection.Server(new AuctionSaleOpenedEvent { House = house });
        connection.Client(new DialogLeaveRequest());
    }

    private static async Task PricesAsync(TestPlay play, TestConnection connection, int sent, int itemId, long average, params long[] lowest)
    {
        Assert.Equal(new AuctionPricesRequest { ItemId = itemId }, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new AuctionPricesEvent { ItemId = itemId, AveragePrice = average, Lowest = new AuctionPricesEvent.Types.LowestPrices { Prices = { lowest } } });
    }

    private static async Task SoldAsync(TestPlay play, TestConnection connection, int sent, int uid, int size, long price, int left)
    {
        Assert.Equal(new AuctionSellRequest { Uid = uid, Quantity = size, Price = price }, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new AuctionLotAddedEvent { Price = price });
        connection.Server(left > 0 ? new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = uid, Quantity = left } } : new ObjectDeletedEvent { Uid = uid });
        connection.Server(new InventoryWeightEvent { Weight = 100, MaxWeight = 1_000 });
    }

    private static async Task LeftAsync(TestPlay play, TestConnection connection, int sent)
    {
        Assert.Equal(new DialogLeaveRequest(), await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });
    }

    private static string[] Warnings(SellActivity sale)
    {
        return [.. sale.Report!.Warnings.Select(text => text.Format.In(CultureInfo.InvariantCulture))];
    }

    private static string[] Would(TestPlay play)
    {
        return [.. play.Log.GetSnapshot().Select(record => record.Message).Where(message => message.Contains("would put", StringComparison.Ordinal)).Select(message => message[(message.IndexOf("lot of ", StringComparison.Ordinal) + 7)..])];
    }

    [Fact]
    public async Task EachStackGoesInTheLargestLotsFirstAtTheLowestPriceOfItsSizeAndTheClientsOwnLeavingClosesNothing()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 112));
        var sale = new SellActivity(new SellSettings(), play.Tables);
        var run = bot.StartActivity(sale);

        await OpenAsync(play, connection, 1);

        // Nobody sells a thousand, whose price is 0.
        await PricesAsync(play, connection, 3, TestPlay.Ash, 10, 11, 95, 900, 0);
        await SoldAsync(play, connection, 4, 12, 100, 900, 12);
        await SoldAsync(play, connection, 5, 12, 10, 95, 2);
        await SoldAsync(play, connection, 6, 12, 1, 11, 1);
        await SoldAsync(play, connection, 7, 12, 1, 11, 0);
        await LeftAsync(play, connection, 8);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(8, connection.Sent.Count);
        Assert.Equal([new DialogLeaveRequest()], connection.Withheld);
        Assert.False(bot.State.IsInDialog);
        Assert.Contains(play.Log.GetSnapshot(), record => record.Message.Contains("4 lots of 1 items for 1017 kamas, 0 items left unsold", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ThePlayersLeavingOfTheHouseOnceTurnedReachesTheServerAndPausesTheBot()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 5));

        bot.StartActivity(new SellActivity(new SellSettings(), play.Tables));
        await OpenAsync(play, connection, 1);
        Assert.Equal(new AuctionPricesRequest { ItemId = TestPlay.Ash }, await TestWalks.SentAsync(play, connection, 3));

        connection.Client(new DialogLeaveRequest());
        await bot.ProcessedAsync();

        Assert.Single(connection.Withheld);
        Assert.True(bot.IsPaused);
    }

    [Fact]
    public async Task AHouseWithNoRoomLeftEndsItsSaleAndTheConsumablesHouseFollows()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 1), Stack(13, TestPlay.Chestnut, 1), Stack(14, TestPlay.Bread, 1));
        var sale = new SellActivity(new SellSettings(), play.Tables);
        var run = bot.StartActivity(sale);

        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.Ash, 10, 10, 0, 0, 0);
        Assert.Equal(new AuctionSellRequest { Uid = 12, Quantity = 1, Price = 10 }, await TestWalks.SentAsync(play, connection, 4));
        connection.Server(new TextInformationEvent { TextId = AuctionHouses.FullTextId, Type = TextInformationType.Error });
        await LeftAsync(play, connection, 5);

        connection.Server(House(AuctionHouseKind.Consumables));
        await OpenAsync(play, connection, 6);
        await PricesAsync(play, connection, 8, TestPlay.Bread, 4, 4, 0, 0, 0);
        await SoldAsync(play, connection, 9, 14, 1, 4, 0);
        await LeftAsync(play, connection, 10);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(["{0}: no room left for another lot", "{0}: no room left for another lot"], Warnings(sale));
        Assert.Equal([TestPlay.Bread], sale.Report!.Counts.Select(count => count.ItemId));
    }

    [Theory]
    [InlineData(4, 0, 0, AuctionLotSize.One, "abnormal")] // Under half the average.
    [InlineData(101, 0, 0, AuctionLotSize.One, "abnormal")] // Over ten times the average.
    [InlineData(0, 0, 0, AuctionLotSize.One, "none")]
    [InlineData(5, 0, 0, AuctionLotSize.One, "1 of item 303 on sale at 5 kamas x12")]
    [InlineData(4, 100, 0, AuctionLotSize.One, "10 of item 303 on sale at 100 kamas x1")]
    [InlineData(10, 100, 0, AuctionLotSize.Ten, "10 of item 303 on sale at 100 kamas x1")]
    [InlineData(10, 100, 3, AuctionLotSize.One, "1 of item 303 on sale at 10 kamas x9")]
    public async Task ADryRunSaysWhatTheSettingsAndThePricesLetItSellAndSellsNothing(long one, long ten, int keep, AuctionLotSize smallest, string expected)
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 12));
        var sale = new SellActivity(new SellSettings { DryRun = true, Keep = keep, SmallestLot = smallest }, play.Tables);
        var run = bot.StartActivity(sale);

        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.Ash, 10, one, ten, 0, 0);
        await LeftAsync(play, connection, 4);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(4, connection.Sent.Count);

        var would = Would(play).GroupBy(line => line).Select(lines => $"{lines.Key} x{lines.Count()}").ToArray();

        switch (expected)
        {
            case "abnormal":
                Assert.Empty(would);
                Assert.Equal(["{0}: the lowest price is too far from the average"], Warnings(sale));
                break;
            case "none":
                Assert.Empty(would);
                Assert.Equal(["{0}: nobody sells it in a size the bags can fill"], Warnings(sale));
                break;
            default:
                Assert.Equal([expected], would);
                Assert.Empty(Warnings(sale));
                break;
        }
    }

    [Fact]
    public async Task WhatTheHouseDoesNotTakeOrTheProfileLeavesOutIsNeverAsked()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 5), Stack(13, TestPlay.Chestnut, 5), Stack(14, TestPlay.Bread, 5), Stack(15, TestPlay.QuestObject, 5));
        var sale = new SellActivity(new SellSettings { Houses = [AuctionHouseKind.Resources], ExcludedItems = [TestPlay.Ash] }, play.Tables);
        var run = bot.StartActivity(sale);

        // The chestnut is of level 20, over the 10 the house takes.
        await OpenAsync(play, connection, 1, maxLevel: 10);
        await LeftAsync(play, connection, 3);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(["{0}: the auction house does not take it, for its type or level"], Warnings(sale));
    }

    [Fact]
    public async Task BagsHoldingNothingToSellEndTheSaleWithoutGoingToAHouse()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(15, TestPlay.QuestObject, 5));
        var run = bot.StartActivity(new SellActivity(new SellSettings(), play.Tables));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
    }
}
