using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Crafting;

/// <summary>The test's recipes, both of the lumberjack: an ash of 2 chestnuts, level 1, and an amulet of 3 ashes, level 1.</summary>
public sealed class CraftActivityTests : IAsyncLifetime
{
    private const int WorkshopInstanceId = 5_511;
    private const int HouseInstanceId = 8_758;
    private const int Offer = 1_790;

    private readonly TestPlay _play = new();
    private readonly GraphicSkills _graphics = new();

    private static InventoryObject Stack(int uid, int itemId, int quantity)
    {
        return new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = itemId, Quantity = quantity }, Position = InventoryItem.NotWorn };
    }

    private static string[] Warnings(CraftActivity activity)
    {
        return [.. activity.Report!.Warnings.Select(text => text.Format.In(CultureInfo.InvariantCulture))];
    }

    private CraftActivity Activity(CraftSettings settings)
    {
        return new CraftActivity(settings, new CraftMeans(_play.World, _play.Tables, _play.Maps, new HarvestSightings(), _graphics, _play.Places, new Regrowths(), new PriceBook(), _play.Time));
    }

    private static CraftSettings Settings(int itemId, int amount)
    {
        return new CraftSettings { Items = [new ItemAmount(itemId, amount)], UseBank = false, Harvest = false };
    }

    private async Task<(TestConnection Connection, BotActor Bot)> InTheWorkshopAsync(int level, params InventoryObject[] bags)
    {
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.InsideMapId);
        var information = TestPlay.Information(301, TestPlay.InsideMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.ChestElementId,
            InteractiveId = AuctionHouses.InteractiveOf(AuctionHouseKind.Resources),
            OnCurrentMap = true,
            EnabledSkills =
            {
                new InteractiveSkill { SkillId = TestPlay.CraftSkill, InstanceId = WorkshopInstanceId },
                new InteractiveSkill { SkillId = AuctionHouses.SkillId, InstanceId = HouseInstanceId },
            },
        });
        connection.Server(information);
        connection.Server(new JobExperiencesEvent { Jobs = { new JobExperience { JobId = TestPlay.Lumberjack, Level = level } } });
        connection.Server(new InventoryContentEvent { Kamas = 10_000, Objects = { bags } });
        connection.Server(new InventoryWeightEvent { Weight = 100, MaxWeight = 1_000 });
        connection.Server(new AveragePricesEvent { Prices = { new AveragePricesEvent.Types.ItemPrice { ItemId = TestPlay.Chestnut, AveragePrice = 10 } } });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private async Task OpenedAsync(TestConnection connection, int sent)
    {
        Assert.Equal(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = WorkshopInstanceId }, await TestWalks.SentAsync(_play, connection, sent));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = TestPlay.CraftSkill });
        connection.Server(new CraftStartedEvent { SkillId = TestPlay.CraftSkill });
    }

    // The two recipes have one ingredient each.
    private async Task<int> CraftedAsync(TestConnection connection, int sent, int itemId, int count, CraftResult result, params InventoryObject[] bags)
    {
        await OpenedAsync(connection, sent);
        Assert.Equal(new CraftRecipeRequest { ItemId = itemId }, await TestWalks.SentAsync(_play, connection, ++sent));
        connection.Server(new ExchangeObjectsAddedEvent());

        if (count > 1)
        {
            Assert.Equal(new CraftCountRequest { Count = count }, await TestWalks.SentAsync(_play, connection, ++sent));
            connection.Server(new CraftCountEvent { Count = count });
        }

        Assert.Equal(new ExchangeReadyRequest { Step = 1, Ready = true }, await TestWalks.SentAsync(_play, connection, ++sent));

        if (result is CraftResult.Success)
            connection.Server(new InventoryContentEvent { Kamas = 10_000, Objects = { bags } });

        connection.Server(new CraftResultEvent { Result = result });
        Assert.Equal(new DialogLeaveRequest(), await TestWalks.SentAsync(_play, connection, ++sent));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });

        return sent + 1;
    }

    [Fact]
    public async Task AnIngredientIsCraftedBeforeWhatItMakesTheWorkshopOpenedForEach()
    {
        var (connection, bot) = await InTheWorkshopAsync(1, Stack(1, TestPlay.Chestnut, 10), Stack(2, TestPlay.Ash, 1));
        var activity = Activity(Settings(TestPlay.Amulet, 2));
        var run = bot.StartActivity(activity);

        var next = await CraftedAsync(connection, 1, TestPlay.Ash, 5, CraftResult.Success, Stack(2, TestPlay.Ash, 6));
        await CraftedAsync(connection, next, TestPlay.Amulet, 2, CraftResult.Success, Stack(3, TestPlay.Amulet, 2));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Empty(Warnings(activity));
        Assert.Equal([TestPlay.Amulet], activity.Report!.Counts.Select(count => count.ItemId));
        Assert.Null(bot.State.Workshop);
    }

    [Fact]
    public async Task ByDefaultNothingIsBoughtAndWhatLacksIsSaid()
    {
        var (connection, bot) = await InTheWorkshopAsync(1);
        var activity = Activity(Settings(TestPlay.Amulet, 1));
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(["{0} not crafted: {1} cannot be had"], Warnings(activity));
        Assert.Empty(connection.Sent.Skip(1));
    }

    [Fact]
    public async Task AProfessionTooLowIsSaidAndTheNextItemIsCrafted()
    {
        var (connection, bot) = await InTheWorkshopAsync(0, Stack(1, TestPlay.Chestnut, 2));
        var activity = Activity(Settings(TestPlay.Ash, 1));
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(["{0} not crafted: {1} level {2} needed"], Warnings(activity));
        Assert.Empty(connection.Sent.Skip(1));
    }

    [Fact]
    public async Task WhatLacksIsBoughtWhenPurchasesAreAllowed()
    {
        var (connection, bot) = await InTheWorkshopAsync(1, Stack(1, TestPlay.Chestnut, 1));
        var settings = Settings(TestPlay.Ash, 1);

        settings.AllowPurchases = true;

        var run = bot.StartActivity(Activity(settings));

        Assert.Equal(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = HouseInstanceId }, await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = AuctionHouses.SkillId });
        connection.Server(new AuctionHouseOpenedEvent { House = new AuctionHouse { MaxLevel = 200, NpcActorId = -1, ItemTypeIds = { TestPlay.WoodType }, LotSizes = { 1, 10, 100, 1_000 } } });
        Assert.Equal(new AuctionOffersRequest { ItemId = TestPlay.Chestnut, IsOpen = true }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new AuctionOffersEvent { ItemId = TestPlay.Chestnut, Offers = { new AuctionOffersEvent.Types.Offer { Uid = Offer, Prices = { 11, 0, 0, 0 } } } });
        Assert.Equal(new AuctionBuyRequest { Uid = Offer, Price = 11, Quantity = 1 }, await TestWalks.SentAsync(_play, connection, 3));
        connection.Server(new AuctionOfferChangedEvent { Uid = Offer, ItemId = TestPlay.Chestnut, Prices = { 11, 0, 0, 0 } });
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = 1, Quantity = 2 } });
        connection.Server(new KamasUpdateEvent { Kamas = 9_989 });
        connection.Server(new AuctionBoughtEvent { Uid = Offer, IsBought = true });
        Assert.Equal(new DialogLeaveRequest(), await TestWalks.SentAsync(_play, connection, 4));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });

        await CraftedAsync(connection, 5, TestPlay.Ash, 1, CraftResult.Success, Stack(2, TestPlay.Ash, 1));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
    }

    [Fact]
    public async Task ACraftRefusedTwiceIsLeftWithItsReason()
    {
        var (connection, bot) = await InTheWorkshopAsync(1, Stack(1, TestPlay.Chestnut, 2));
        var activity = Activity(Settings(TestPlay.Ash, 1));
        var run = bot.StartActivity(activity);

        var next = await CraftedAsync(connection, 1, TestPlay.Ash, 1, CraftResult.Impossible);
        await CraftedAsync(connection, next, TestPlay.Ash, 1, CraftResult.Impossible);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Contains("{0}: the workshop refused the craft", Warnings(activity));
    }

    [Fact]
    public void WhatTheProfessionsGatherAtTheirLevelIsHarvested()
    {
        var means = new CraftMeans(_play.World, _play.Tables, _play.Maps, new HarvestSightings(), _graphics, _play.Places, new Regrowths(), new PriceBook(), _play.Time);
        var state = new CharacterState { Key = TestPlay.Key, Name = "Name", Jobs = ImmutableSortedDictionary<int, CharacterJob>.Empty.Add(TestPlay.Lumberjack, new CharacterJob(TestPlay.Lumberjack, 1, 0, 0, 0, [])) };

        Assert.True(means.MayHarvest(state, TestPlay.Ash));
        Assert.False(means.MayHarvest(state, TestPlay.Chestnut));
    }

    [Fact]
    public async Task TheHarvestOfAnIngredientFindsItsOwnPlaces()
    {
        var (connection, bot) = await _play.EnterAsync(301);

        connection.Server(new JobExperiencesEvent { Jobs = { new JobExperience { JobId = TestPlay.Lumberjack, Level = 1 } } });
        connection.Server(new InventoryWeightEvent { Weight = 100, MaxWeight = 1_000 });
        await bot.ProcessedAsync();

        // With no place to go to, it ended at once, and the craft went without it.
        var run = bot.StartActivity(new CraftMeans(_play.World, _play.Tables, _play.Maps, new HarvestSightings(), _graphics, _play.Places, new Regrowths(), new PriceBook(), _play.Time).HarvestOf(TestPlay.Ash, false));
        var later = _play.Time.GetUtcNow() + TimeSpan.FromSeconds(5);

        await _play.AdvanceUntilAsync(() => run.IsOver || _play.Time.GetUtcNow() >= later, TimeSpan.FromMilliseconds(500));

        Assert.False(run.IsOver, run.IsOver ? $"{await run.Completion} {run.Failure?.Message}" : "");
    }

    public ValueTask InitializeAsync()
    {
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    // D750: enough chestnut for the amulets' ash, but all of it kept: none is used, and none bought to make up for it.
    [Fact]
    public async Task AProtectedIngredientIsNeitherUsedNorBought()
    {
        var (connection, bot) = await InTheWorkshopAsync(1, Stack(1, TestPlay.Chestnut, 10));
        var settings = Settings(TestPlay.Ash, 1);

        settings.AllowPurchases = true;
        _play.Guard.Use([Rule(StockRuleKind.Protect, TestPlay.Chestnut)]);

        var activity = Activity(settings);
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(["{0} is protected by your rules: it is not used up"], Warnings(activity));
        Assert.Empty(connection.Sent.Skip(1));
    }

    [Fact]
    public async Task OnlyWhatIsAboveTheLeastKeptIsCrafted()
    {
        var (connection, bot) = await InTheWorkshopAsync(1, Stack(1, TestPlay.Chestnut, 10));

        _play.Guard.Use([Rule(StockRuleKind.Keep, TestPlay.Chestnut, 9)]);

        var activity = Activity(Settings(TestPlay.Ash, 1));
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(["{0} not crafted: {1} cannot be had"], Warnings(activity));
        Assert.Empty(connection.Sent.Skip(1));
    }

    private static StockRule Rule(StockRuleKind kind, int itemId, long quantity = 0, StockUse use = StockUse.Other)
    {
        return new StockRule(kind, itemId, 0, 0, 0, quantity, use, null, DateTimeOffset.UnixEpoch);
    }
}
