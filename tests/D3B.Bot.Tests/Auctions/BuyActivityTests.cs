using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Auctions;

public sealed class BuyActivityTests
{
    private const int HouseInstanceId = 8_758;
    private const int Offer = 1_790;

    private static readonly InteractiveUseRequest _use = new() { ElementId = TestPlay.ChestElementId, SkillInstanceId = HouseInstanceId };

    private static async Task<(TestConnection Connection, BotActor Bot)> ByTheHouseAsync(TestPlay play, long kamas = 10_000, int weight = 100, int held = 0)
    {
        var (connection, bot) = await play.EnterAsync(301, TestPlay.InsideMapId);
        var information = TestPlay.Information(301, TestPlay.InsideMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.ChestElementId,
            InteractiveId = AuctionHouses.InteractiveOf(AuctionHouseKind.Resources),
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = AuctionHouses.SkillId, InstanceId = HouseInstanceId } },
        });

        connection.Server(information);

        // The purse and what the bags hold come together: an activity that resumes never sees one without the other.
        var content = new InventoryContentEvent { Kamas = kamas };

        if (held > 0)
            content.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 7, ItemId = TestPlay.Ash, Quantity = held }, Position = InventoryItem.NotWorn });

        connection.Server(content);
        connection.Server(new InventoryWeightEvent { Weight = weight, MaxWeight = 1_000 });
        connection.Server(new AveragePricesEvent { Prices = { new AveragePricesEvent.Types.ItemPrice { ItemId = TestPlay.Ash, AveragePrice = 10 } } });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private static async Task OpenAsync(TestPlay play, TestConnection connection, int sent)
    {
        Assert.Equal(_use, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = AuctionHouses.SkillId });
        connection.Server(new AuctionHouseOpenedEvent { House = new AuctionHouse { MaxLevel = 200, NpcActorId = -1, ItemTypeIds = { TestPlay.WoodType }, LotSizes = { 1, 10, 100, 1_000 } } });
    }

    private static async Task OffersAsync(TestPlay play, TestConnection connection, int sent, int itemId, params long[] prices)
    {
        Assert.Equal(new AuctionOffersRequest { ItemId = itemId, IsOpen = true }, await TestWalks.SentAsync(play, connection, sent));

        var offers = new AuctionOffersEvent { ItemId = itemId };

        if (prices.Length > 0)
            offers.Offers.Add(new AuctionOffersEvent.Types.Offer { Uid = Offer, Prices = { prices } });

        connection.Server(offers);
    }

    /// <summary>A purchase as the owner's captures order its answers: what the next lots sell at, the kamas, the stack, the weight, then the end.</summary>
    private static async Task BoughtAsync(TestPlay play, TestConnection connection, int sent, int size, long price, long kamasLeft, params long[] next)
    {
        Assert.Equal(new AuctionBuyRequest { Uid = Offer, Price = price, Quantity = size }, await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new AuctionOfferChangedEvent { Uid = Offer, ItemId = TestPlay.Ash, Prices = { next } });
        connection.Server(new KamasUpdateEvent { Kamas = kamasLeft });
        connection.Server(new InventoryWeightEvent { Weight = 100, MaxWeight = 1_000 });
        connection.Server(new AuctionBoughtEvent { Uid = Offer, IsBought = true });
    }

    private static async Task LeftAsync(TestPlay play, TestConnection connection, int sent)
    {
        Assert.Equal(new DialogLeaveRequest(), await TestWalks.SentAsync(play, connection, sent));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });
    }

    private static BuySettings Settings(int amount, bool allowed = true, int budget = 10_000)
    {
        return new BuySettings { Items = [new ItemAmount(TestPlay.Ash, amount)], AllowPurchases = allowed, Budget = budget };
    }

    private static string[] Warnings(BuyActivity activity)
    {
        return [.. activity.Report!.Warnings.Select(text => text.Format.In(CultureInfo.InvariantCulture))];
    }

    [Fact]
    public async Task TheCheapestLotGoesFirstAndEachPurchaseSaysTheNextPrices()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(Settings(12), play.Tables);
        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 9, 80, 0, 0);
        await BoughtAsync(play, connection, 3, 10, 80, 9_920, 9, 100, 0, 0);
        await BoughtAsync(play, connection, 4, 1, 9, 9_911, 11, 100, 0, 0);
        await BoughtAsync(play, connection, 5, 1, 11, 9_900, 11, 100, 0, 0);
        await LeftAsync(play, connection, 6);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(Warnings(activity));
        Assert.Equal([TestPlay.Ash], activity.Report!.Counts.Select(count => count.ItemId));
        Assert.Contains(play.Log.GetSnapshot(), record => record.Message.Contains("bought a lot of 1 of item 303 for 11 kamas, 9900 left to spend", StringComparison.Ordinal));
    }

    // The connection is cut between the request and its answer. The purse of the next one tells: paid, it is never bought twice.
    [Theory]
    [InlineData(9_920, 10, false, 0)]
    [InlineData(9_920, 0, false, 1)]
    [InlineData(10_000, 0, true, 0)]
    public async Task APurchaseCutBeforeItsAnswerIsMadeAgainOnlyIfItWasNot(long kamas, int held, bool buys, int warnings)
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(Settings(10), play.Tables);
        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 0, 80, 0, 0);
        Assert.IsType<AuctionBuyRequest>(await TestWalks.SentAsync(play, connection, 3));
        connection.Close();
        await bot.ProcessedAsync();

        (connection, _) = await ByTheHouseAsync(play, kamas, held: held);

        if (buys)
        {
            await OpenAsync(play, connection, 1);
            await OffersAsync(play, connection, 2, TestPlay.Ash, 0, 80, 0, 0);
            await BoughtAsync(play, connection, 3, 10, 80, 9_920, 0, 80, 0, 0);
            await LeftAsync(play, connection, 4);
        }

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(buys ? 1 : 0, connection.Sent.OfType<AuctionBuyRequest>().Count());
        Assert.Equal(warnings, Warnings(activity).Length);
    }

    [Fact]
    public async Task ByDefaultNothingIsBoughtAndTheBotSaysWhatItWouldBuy()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(new BuySettings { Items = [new ItemAmount(TestPlay.Ash, 11)] }, play.Tables);
        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 9, 80, 0, 0);
        await LeftAsync(play, connection, 3);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(3, connection.Sent.Count);
        Assert.Contains(play.Log.GetSnapshot(), record => record.Message.Contains("would buy a lot of 10 of item 303 for 80 kamas", StringComparison.Ordinal));
        Assert.Contains(play.Log.GetSnapshot(), record => record.Message.Contains("would buy a lot of 1 of item 303 for 9 kamas", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheBudgetIsNeverPassedAndTheRestIsSaid()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(Settings(20, budget: 100), play.Tables);
        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 0, 80, 0, 0);
        await BoughtAsync(play, connection, 3, 10, 80, 9_920, 0, 80, 0, 0);
        await LeftAsync(play, connection, 4);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(["{0}: not enough left of the budget"], Warnings(activity));
    }

    [Fact]
    public async Task ARepeatedStepSharesTheBudgetOfTheWholeRun()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);

        // A sequence makes a new activity at each pass of a step it repeats (D731).
        BuyActivity[] passes = [new(Settings(10, budget: 100), play.Tables), new(Settings(10, budget: 100), play.Tables)];
        var run = bot.StartActivity(new InTurnActivity(passes));

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 0, 80, 0, 0);
        await BoughtAsync(play, connection, 3, 10, 80, 9_920, 0, 80, 0, 0);
        await LeftAsync(play, connection, 4);
        await OpenAsync(play, connection, 5);
        await OffersAsync(play, connection, 6, TestPlay.Ash, 0, 80, 0, 0);
        await LeftAsync(play, connection, 7);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(["{0}: not enough left of the budget"], Warnings(passes[1]));
    }

    [Fact]
    public async Task APriceThatChangedIsReadAgainAndASecondRefusalLeavesTheItem()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(Settings(1), play.Tables);
        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 9, 0, 0, 0);
        Assert.Equal(new AuctionBuyRequest { Uid = Offer, Price = 9, Quantity = 1 }, await TestWalks.SentAsync(play, connection, 3));
        connection.Server(new TextInformationEvent { TextId = 70, Type = TextInformationType.Error });
        connection.Server(new AuctionBoughtEvent { Uid = Offer });
        Assert.Equal(new AuctionOffersRequest { ItemId = TestPlay.Ash }, await TestWalks.SentAsync(play, connection, 4));
        await OffersAsync(play, connection, 5, TestPlay.Ash, 10, 0, 0, 0);
        Assert.Equal(new AuctionBuyRequest { Uid = Offer, Price = 10, Quantity = 1 }, await TestWalks.SentAsync(play, connection, 6));
        connection.Server(new ExchangeErrorEvent { Error = ExchangeError.Purchase });
        await LeftAsync(play, connection, 7);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(["{0}: the server refused the purchase"], Warnings(activity));
        Assert.Empty(activity.Report!.Counts);
    }

    [Fact]
    public async Task AnItemNoHouseSellsIsSaidWithoutGoingAnywhere()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(new BuySettings { Items = [new ItemAmount(TestPlay.QuestObject, 1)], AllowPurchases = true }, play.Tables);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, bot.StartActivity(activity).Completion));
        Assert.Empty(connection.Sent);
        Assert.Equal(["{0}: not sold in the auction houses"], Warnings(activity));
    }

    [Theory]
    [InlineData(3, 1, 20, null)] // Three at 20 each cost more than ten at 50.
    [InlineData(2, 1, 20, null)] // Two at 20 cost less.
    [InlineData(3, 1, 10, UnboughtReason.TooDear)]
    public void ALargerLotIsBoughtOnlyWhenItCostsLessThanWhatIsWanted(int wanted, int smallest, long limit, UnboughtReason? expected)
    {
        var lot = AuctionLot.Choose([new AuctionLot(1, 1, 20), new AuctionLot(1, 10, 50), new AuctionLot(1, 100, 0)], wanted, limit, 1_000, 1_000, 1_000, out var reason);

        if (expected is { } left)
            Assert.Equal((null, left), (lot, reason));
        else
            Assert.Equal(wanted is 3 ? 10 : smallest, lot!.Value.Size);
    }

    [Theory]
    [InlineData(19, 1_000, 1_000, UnboughtReason.Budget)]
    [InlineData(1_000, 19, 1_000, UnboughtReason.Kamas)]
    [InlineData(1_000, 1_000, 0, UnboughtReason.NoRoom)]
    public void WhatKeepsALotFromBeingBoughtIsSaid(long budget, long kamas, long room, UnboughtReason expected)
    {
        Assert.Null(AuctionLot.Choose([new AuctionLot(1, 1, 20)], 1, 20, budget, kamas, room, out var reason));
        Assert.Equal(expected, reason);
    }

    [Fact]
    public void AnItemsOwnPriceComesBeforeTheShareOfItsAverage()
    {
        var settings = new BuySettings { MostShare = 150, MostPrices = [new ItemAmount(TestPlay.Bread, 7)] };

        Assert.Equal(15, settings.LimitOf(TestPlay.Ash, 10));
        Assert.Equal(7, settings.LimitOf(TestPlay.Bread, 1_000));
        Assert.Null(settings.LimitOf(TestPlay.Ash, 0));
    }

    // D751: the session's limit is reached with one lot of the three bought, whatever the profile's own budget.
    [Fact]
    public async Task TheOwnersLimitStopsAPurchaseUnderWay()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(Settings(30), play.Tables);

        play.Spending.PerSession = 100;

        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 0, 80, 0, 0);
        await BoughtAsync(play, connection, 3, 10, 80, 9_920, 0, 80, 0, 0);
        await LeftAsync(play, connection, 4);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Contains("your spending limits", Assert.Single(Warnings(activity)), StringComparison.Ordinal);
        Assert.Equal(80, play.Spending.Today);
    }

    [Fact]
    public async Task NothingIsBoughtWhileTheSpendingIsCut()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var activity = new BuyActivity(Settings(10), play.Tables);

        play.Spending.IsCut = true;

        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Contains("your spending limits", Assert.Single(Warnings(activity)), StringComparison.Ordinal);
        Assert.Empty(connection.Sent.Skip(1));
    }

    // D757: a profile that pays any price still asks before one five times over the usual.
    [Fact]
    public async Task APurchaseFarOverTheUsualPriceIsLeftWithAQuestion()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await ByTheHouseAsync(play);
        var settings = Settings(10);

        settings.MostPrices = [new ItemAmount(TestPlay.Ash, 1_000)];
        settings.Budget = 9_000;

        var activity = new BuyActivity(settings, play.Tables);
        var run = bot.StartActivity(activity);

        await OpenAsync(play, connection, 1);
        await OffersAsync(play, connection, 2, TestPlay.Ash, 0, 500, 0, 0);
        await LeftAsync(play, connection, 3);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Contains("far over its usual price", Assert.Single(Warnings(activity)), StringComparison.Ordinal);
        Assert.Equal((false, 500, 100), (play.Bots.Unusual.Pending[0].IsSale, play.Bots.Unusual.Pending[0].Price, play.Bots.Unusual.Pending[0].Usual));
        Assert.Equal(0, play.Spending.Today);
    }
}
