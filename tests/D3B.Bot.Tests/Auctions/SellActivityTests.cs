using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Items;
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
        var house = new AuctionHouse { MaxLevel = maxLevel, NpcActorId = -1, ItemTypeIds = { TestPlay.WoodType, BreadType, ItemType.SmithmagicRune, TestPlay.AmuletType }, LotSizes = { 1, 10, 100, 1_000 } };

        Assert.Equal(_use, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = AuctionHouses.SkillId });
        connection.Server(new AuctionHouseOpenedEvent { House = house });

        Assert.Equal(new NpcActionRequest { Action = AuctionHouses.SellAction, MapId = TestPlay.InsideMapId, NpcActorId = -1 }, await TestWalks.SentAsync(play, connection, sent + 1));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });
        connection.Server(new AuctionSaleOpenedEvent { House = house });
        connection.Client(new DialogLeaveRequest());
    }

    private static AveragePricesEvent Averages(params (int ItemId, long Price)[] prices)
    {
        return new AveragePricesEvent { Prices = { prices.Select(price => new AveragePricesEvent.Types.ItemPrice { ItemId = price.ItemId, AveragePrice = price.Price }) } };
    }

    /// <summary>The banker's question, then the bank opened holding the stacks given, as the transfer's tests order them.</summary>
    private static async Task OpenBankAsync(TestPlay play, TestConnection connection, int sent, params InventoryObject[] stacks)
    {
        Assert.Equal(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.BankerActorId }, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new NpcDialogCreationEvent { MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.BankerActorId });
        connection.Server(new NpcDialogQuestionEvent { MessageId = 48_366, Replies = { new NpcReply { ReplyId = TestPlay.ChestReplyId } } });

        Assert.Equal(new NpcDialogReplyRequest { ReplyId = TestPlay.ChestReplyId }, await TestWalks.SentAsync(play, connection, sent + 1));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });
        connection.Server(new ExchangeStartedWithStorageEvent { Type = ExchangeType.Storage, MaxSlots = int.MaxValue });
        connection.Server(new StorageContentEvent { Objects = { stacks } });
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

    private static InventoryObject Sourced(int uid, int itemId, params (InventorySource Source, int Quantity)[] places)
    {
        var stack = Stack(uid, itemId, places.Sum(place => place.Quantity));

        stack.Item.Sources.Add(places.Select(place => new SourcedQuantity { Source = place.Source, Quantity = place.Quantity }));

        return stack;
    }

    /// <summary>The other places asked for, and the house's list of every stack, or no answer when none is given.</summary>
    private static async Task ShownAsync(TestPlay play, TestConnection connection, int sent, InventorySource[] asked, params InventoryObject[]? stacks)
    {
        Assert.Equal(new InventorySourcesRequest { Sources = { asked }, Use = InventoryUse.Auction }, await TestWalks.SentAsync(play, connection, sent));

        if (stacks is not null)
            connection.Server(new InventoryContentEvent { Kamas = 1_000, Objects = { stacks } });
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
        Assert.Equal(["The resources’ auction house is full: {0} items left unsold"], Warnings(sale));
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
    public async Task RunesAreSoldInTheirOwnHouseAndLeftByAProfileOfTheResources()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.VitalityRune, 10));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, bot.StartActivity(new SellActivity(new SellSettings(), play.Tables)).Completion));
        Assert.Empty(connection.Sent);

        connection.Server(House(AuctionHouseKind.Runes));

        var run = bot.StartActivity(new SellActivity(new SellSettings { Houses = [AuctionHouseKind.Runes] }, play.Tables));

        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.VitalityRune, 20, 20, 190, 0, 0);
        await SoldAsync(play, connection, 4, 12, 10, 190, 0);
        await LeftAsync(play, connection, 5);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
    }

    [Fact]
    public async Task AnEquipmentRolledBetterThanTheProfileSellsStaysInTheBags()
    {
        await using var play = new TestPlay();
        var perfect = Stack(12, TestPlay.Amulet, 1);
        var poor = Stack(13, TestPlay.Amulet, 1);

        perfect.Item.Effects.Add([new ObjectEffect { EffectId = TestPlay.VitalityEffect, Value = 60 }, new ObjectEffect { EffectId = TestPlay.ActionPointEffect, Value = 1 }]);
        poor.Item.Effects.Add(new ObjectEffect { EffectId = TestPlay.VitalityEffect, Value = 41 });

        var (connection, bot) = await ByTheHouseAsync(play, perfect, poor);
        var sale = new SellActivity(new SellSettings { Houses = [AuctionHouseKind.Equipment] }, play.Tables);
        var run = bot.StartActivity(sale);

        connection.Server(House(AuctionHouseKind.Equipment));
        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.Amulet, 5_000, 4_000, 0, 0, 0);
        await SoldAsync(play, connection, 4, 13, 1, 4_000, 0);
        await LeftAsync(play, connection, 5);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(["{0}: rolled too well to be sold at the lowest price"], Warnings(sale));
    }

    [Theory]
    [InlineData(78, (int)ItemCategory.Resource, AuctionHouseKind.Runes)]
    [InlineData(328, (int)ItemCategory.Consumable, AuctionHouseKind.Souls)]
    [InlineData(18, (int)ItemCategory.Equipment, AuctionHouseKind.Creatures)]
    [InlineData(246, 5, AuctionHouseKind.Cosmetics)]
    [InlineData(1, (int)ItemCategory.Equipment, AuctionHouseKind.Equipment)]
    [InlineData(AuctionHouses.FullSoulStoneType, (int)ItemCategory.Consumable, null)]
    [InlineData(126, 3, null)]
    public void EachTypeOfItemsHasItsHouse(int type, int category, AuctionHouseKind? expected)
    {
        Assert.Equal(expected, AuctionHouses.HouseOf(new ItemType(type, 0, 0, category)));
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

    [Fact]
    public async Task TheDearestLotsGoFirstTheOnesUnderTheLeastValueAreNotAskedAndAnItemTakesNoMoreLotsThanTheProfileLetsIt()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 5), Stack(13, TestPlay.Chestnut, 30), Stack(14, TestPlay.Bread, 9));

        connection.Server(Averages((TestPlay.Ash, 100), (TestPlay.Chestnut, 50), (TestPlay.Bread, 3)));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new SellActivity(new SellSettings { LeastLotValue = 50, MostLots = 2 }, play.Tables));

        // Ten chestnuts are worth 500, an ash 100, a bread 3.
        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.Chestnut, 50, 0, 480, 0, 0);
        await SoldAsync(play, connection, 4, 13, 10, 480, 20);
        await SoldAsync(play, connection, 5, 13, 10, 480, 10);
        await PricesAsync(play, connection, 6, TestPlay.Ash, 100, 90, 0, 0, 0);
        await SoldAsync(play, connection, 7, 12, 1, 90, 4);
        await SoldAsync(play, connection, 8, 12, 1, 90, 3);
        await LeftAsync(play, connection, 9);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(9, connection.Sent.Count);
    }

    [Fact]
    public async Task TheBankAndTheHavenBagAreSoldFromTheHouseItselfAndNeverTakenForWhatIsCarried()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);

        connection.Server(Averages((TestPlay.Ash, 100), (TestPlay.Chestnut, 50)));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new SellActivity(new SellSettings { FromBank = true, FromHavenBag = true, Houses = [AuctionHouseKind.Resources] }, play.Tables));

        await OpenAsync(play, connection, 1);
        await ShownAsync(play, connection, 3, [InventorySource.Bank, InventorySource.HavenBag],
            Sourced(500, TestPlay.Ash, (InventorySource.Bank, 11)), Sourced(501, TestPlay.Chestnut, (InventorySource.Bags, 2), (InventorySource.HavenBag, 8)));
        await PricesAsync(play, connection, 4, TestPlay.Ash, 100, 90, 950, 0, 0);

        // Only the two chestnuts of the bags are carried.
        Assert.Equal([(501, 2)], bot.State.Inventory.Values.Select(stack => (stack.Uid, stack.Quantity)));

        await SoldAsync(play, connection, 5, 500, 10, 950, 1);
        await SoldAsync(play, connection, 6, 500, 1, 90, 0);
        await PricesAsync(play, connection, 7, TestPlay.Chestnut, 50, 0, 480, 0, 0);
        await SoldAsync(play, connection, 8, 501, 10, 480, 0);
        await LeftAsync(play, connection, 9);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(9, connection.Sent.Count);
        Assert.Empty(bot.State.Inventory);
    }

    [Fact]
    public async Task ASaleOfTheBankAloneLeavesTheBagsAndTheStacksTheyShare()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 5));
        var run = bot.StartActivity(new SellActivity(new SellSettings { FromBags = false, FromBank = true, Houses = [AuctionHouseKind.Resources] }, play.Tables));

        await OpenAsync(play, connection, 1);
        await ShownAsync(play, connection, 3, [InventorySource.Bank],
            Sourced(12, TestPlay.Ash, (InventorySource.Bags, 5), (InventorySource.Bank, 5)), Sourced(501, TestPlay.Chestnut, (InventorySource.Bank, 1)));
        await PricesAsync(play, connection, 4, TestPlay.Chestnut, 50, 50, 0, 0, 0);
        await SoldAsync(play, connection, 5, 501, 1, 50, 0);
        await LeftAsync(play, connection, 6);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(6, connection.Sent.Count);
    }

    [Fact]
    public async Task AHouseThatDoesNotShowTheBankSendsTheBotToItWhereWhatIsNotSoldGoesBack()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(14, TestPlay.Bread, 2));

        // 100 pods free, an ash weighing 5.
        connection.Server(new InventoryWeightEvent { Weight = 900, MaxWeight = 1_000 });
        connection.Server(Averages((TestPlay.Ash, 100), (TestPlay.Bread, 3)));
        await bot.ProcessedAsync();

        var sale = new SellActivity(new SellSettings { FromBank = true, Houses = [AuctionHouseKind.Resources] }, play.Tables);
        var run = bot.StartActivity(sale);

        await OpenAsync(play, connection, 1);
        await ShownAsync(play, connection, 3, [InventorySource.Bank], null);
        await LeftAsync(play, connection, 4);

        await OpenBankAsync(play, connection, 5, Stack(500, TestPlay.Ash, 35), Stack(501, TestPlay.Bread, 4));
        Assert.Equal(new ExchangeObjectMoveRequest { Uid = 500, Quantity = -20 }, await TestWalks.SentAsync(play, connection, 7));
        connection.Server(new ObjectAddedEvent { Object = Stack(40, TestPlay.Ash, 20) });
        connection.Server(new StorageObjectUpdateEvent { Object = Stack(500, TestPlay.Ash, 15) });
        connection.Server(new InventoryWeightEvent { Weight = 1_000, MaxWeight = 1_000 });
        await LeftAsync(play, connection, 8);

        await OpenAsync(play, connection, 9);
        await PricesAsync(play, connection, 11, TestPlay.Ash, 100, 0, 950, 0, 0);
        await SoldAsync(play, connection, 12, 40, 10, 950, 10);
        await SoldAsync(play, connection, 13, 40, 10, 950, 0);
        await LeftAsync(play, connection, 14);

        // The 15 left fit whole now; only ten of them sell, and the five left go back.
        await OpenBankAsync(play, connection, 15, Stack(500, TestPlay.Ash, 15), Stack(501, TestPlay.Bread, 4));
        Assert.Equal(new ExchangeTransferToInventoryRequest { Uids = { 500 } }, await TestWalks.SentAsync(play, connection, 17));
        connection.Server(new StorageObjectsRemovedEvent { Uids = { 500 } });
        connection.Server(new ObjectsAddedEvent { Objects = { Stack(500, TestPlay.Ash, 15) } });
        connection.Server(new InventoryWeightEvent { Weight = 175, MaxWeight = 1_000 });
        await LeftAsync(play, connection, 18);

        await OpenAsync(play, connection, 19);
        await PricesAsync(play, connection, 21, TestPlay.Ash, 100, 0, 950, 0, 0);
        await SoldAsync(play, connection, 22, 500, 10, 950, 5);
        await LeftAsync(play, connection, 23);

        await OpenBankAsync(play, connection, 24, Stack(501, TestPlay.Bread, 4));
        Assert.Equal(new ExchangeTransferFromInventoryRequest { Uids = { 500 } }, await TestWalks.SentAsync(play, connection, 26));
        connection.Server(new ObjectsDeletedEvent { Uids = { 500 } });
        connection.Server(new StorageObjectUpdateEvent { Object = Stack(500, TestPlay.Ash, 5) });
        connection.Server(new InventoryWeightEvent { Weight = 100, MaxWeight = 1_000 });
        await LeftAsync(play, connection, 27);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(27, connection.Sent.Count);
        Assert.Equal(["The auction house did not show the bank or the haven bag"], Warnings(sale));
        Assert.Contains(play.Log.GetSnapshot(), record => record.Message.Contains("3 lots of 1 items for 2850 kamas", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ADryRunOfTheBankAsksTheHouseForItAndSellsNothing()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var run = bot.StartActivity(new SellActivity(new SellSettings { FromBank = true, DryRun = true, Houses = [AuctionHouseKind.Resources] }, play.Tables));

        await OpenAsync(play, connection, 1);
        await ShownAsync(play, connection, 3, [InventorySource.Bank], Sourced(500, TestPlay.Ash, (InventorySource.Bank, 3_000)));
        await PricesAsync(play, connection, 4, TestPlay.Ash, 10, 10, 95, 0, 0);
        await LeftAsync(play, connection, 5);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(5, connection.Sent.Count);

        // A house takes 200 lots, which a dry run counts by itself.
        Assert.Equal(AuctionHouses.MostLots, Would(play).Length);
    }

    // D750: 25 carried, 12 reserved for a quest: one lot of 10 goes, and the bread protected is said.
    [Fact]
    public async Task WhatTheOwnersRulesHoldBackIsNotSold()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(1, TestPlay.Ash, 25), Stack(2, TestPlay.Chestnut, 25));
        var activity = new SellActivity(new SellSettings { SmallestLot = AuctionLotSize.Ten }, play.Tables);

        play.Guard.Use([new StockRule(StockRuleKind.Reserve, TestPlay.Ash, 0, 0, 0, 12, StockUse.Quest, null, DateTimeOffset.UnixEpoch), new StockRule(StockRuleKind.Protect, TestPlay.Chestnut, 0, 0, 0, 0, StockUse.Other, null, DateTimeOffset.UnixEpoch)]);

        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.Ash, 10, 10, 100, 1_000, 10_000);
        await SoldAsync(play, connection, 4, 1, 10, 100, 15);
        await LeftAsync(play, connection, 5);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Contains(activity.Report!.Warnings, warning => warning.Format.In(CultureInfo.InvariantCulture).Contains("protected, reserved or kept", StringComparison.Ordinal));
    }

    // D757: left with a question, then sold once the owner agreed to it.
    [Fact]
    public async Task AnUnusualPriceWaitsForTheOwnerWhileTheSaleGoesOn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play, Stack(12, TestPlay.Ash, 12));
        var sale = new SellActivity(new SellSettings(), play.Tables);
        var run = bot.StartActivity(sale);

        await OpenAsync(play, connection, 1);
        await PricesAsync(play, connection, 3, TestPlay.Ash, 10, 4, 30, 0, 0);
        await LeftAsync(play, connection, 4);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Contains("unusual price", Assert.Single(Warnings(sale)), StringComparison.Ordinal);

        var asked = Assert.Single(play.Bots.Unusual.Pending);

        Assert.Equal((true, TestPlay.Ash, 10, 30, 100), (asked.IsSale, asked.ItemId, asked.Quantity, asked.Price, asked.Usual));
        play.Bots.Unusual.Answer(asked, true);
        Assert.True(play.Bots.Unusual.Confirms(asked with { Price = 28 }));
    }
}
