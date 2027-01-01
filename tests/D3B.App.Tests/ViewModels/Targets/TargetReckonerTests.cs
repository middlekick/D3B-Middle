using D3B.App.ViewModels.Jobs;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.Targets;
using D3B.Bot.Crafting;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using D3B.Storage.Runs;
using D3B.Studio.Targets;

namespace D3B.App.Tests.ViewModels.Targets;

/// <summary>The ways to have a result, and how long each takes as a range (D825).</summary>
public sealed class TargetReckonerTests : IAsyncDisposable
{
    private static readonly DateTimeOffset _start = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static RunRecord Run(double hours, long ash, string title = "Wood", long kamas = 0, int fights = 0)
    {
        return new RunRecord { Title = title, StartedAt = _start, LastAt = _start.AddHours(hours), EndedAt = _start.AddHours(hours), Items = new() { [TestPlay.Ash] = ash }, Kamas = kamas, FightsWon = fights };
    }

    private async Task<IReadOnlyList<TargetOffer>> OffersAsync(Target target, long left, Dictionary<int, long>? prices = null, bool gathers = true, params RunRecord[] runs)
    {
        var (connection, bot) = await _play.EnterAsync(301);

        connection.Server(new InventoryContentEvent { Kamas = 1_000 });
        await bot.ProcessedAsync();

        bool Gives(int item, CraftSource source)
        {
            return gathers && source is CraftSource.Harvest;
        }

        return new TargetReckoner(_play.Tables, new CraftReckoner(_play.Tables, prices ?? [], bot.State, null, null, Gives, new Dictionary<int, double>()), null, prices ?? [], Gives, runs, [("wood", "Wood"), ("idle", "Idle")], new QuestTimes()).OffersFor(target, bot.State, left);
    }

    [Fact]
    public async Task WhatIsFreeIsAdvisedFirstAndBuyingIsOfferedLastWithItsCost()
    {
        var offers = await OffersAsync(new Target("a", TargetKind.Item, TestPlay.Ash, 100), 60, new() { [TestPlay.Ash] = 120 });

        Assert.Equal([TargetWay.Harvest, TargetWay.Buy], offers.Select(offer => offer.Way));
        Assert.Equal((0, false, null), (offers[0].Cost, offers[0].Buys, offers[0].Trust));
        Assert.True(offers[0].Time!.Value.Least < offers[0].Time!.Value.Most);
        Assert.Equal((7_200, true), (offers[1].Cost, offers[1].Buys));
    }

    [Fact]
    public async Task TheTimeMeasuredIsARangeBetweenTheSessionsNeverAPromise()
    {
        var target = new Target("a", TargetKind.Item, TestPlay.Ash, 500);
        var alone = (await OffersAsync(target, 300, null, true, Run(1, 100)))[0];
        var several = (await OffersAsync(target, 300, null, true, Run(2, 100), Run(1, 150), Run(0.05, 900)))[0];

        // A hundred an hour: three hours, said from half to twice after one session alone.
        Assert.Equal((TimeSpan.FromHours(1.5), TimeSpan.FromHours(3), TimeSpan.FromHours(6), ZoneTrust.Fragile), (alone.Time!.Value.Least, alone.Time!.Value.Usual, alone.Time!.Value.Most, alone.Trust));

        // Fifty then a hundred and fifty an hour; three minutes tell nothing.
        Assert.Equal((TimeSpan.FromHours(2), TimeSpan.FromHours(6), ZoneTrust.Fair), (several.Time!.Value.Least, several.Time!.Value.Most, several.Trust));
    }

    [Fact]
    public async Task ASessionOfFightsSaysNothingOfAHarvest()
    {
        var offer = (await OffersAsync(new Target("a", TargetKind.Item, TestPlay.Ash, 500), 300, null, true, Run(1, 100, fights: 40)))[0];

        Assert.Equal((TargetWay.Harvest, null), (offer.Way, offer.Trust));
    }

    [Fact]
    public async Task ASumIsHadByTheProfilesThatBroughtKamasAndByNoOther()
    {
        var target = new Target("a", TargetKind.Kamas, 0, 21_000);
        var offer = Assert.Single(await OffersAsync(target, 0, null, true, Run(1, 0, kamas: 10_000), Run(1, 0, "Idle"), Run(1, 0, "Gone", 90_000)));

        Assert.Equal((TargetWay.Profile, ("wood", "Wood"), TimeSpan.FromHours(2)), (offer.Way, offer.Profile, offer.Time!.Value.Usual));
        Assert.Empty(await OffersAsync(target, 0, null, true, Run(1, 0, "Idle")));
    }

    [Fact]
    public async Task ALevelHasNoTimeForTheGameDoesNotTellIt()
    {
        var offer = Assert.Single(await OffersAsync(new Target("a", TargetKind.Level, 0, 200), 0));

        Assert.Equal((TargetWay.Fight, null), (offer.Way, offer.Time));
    }

    [Fact]
    public async Task EachWayIsSaidOnceWithWhatItIsTheBestAt()
    {
        var target = new Target("a", TargetKind.Item, TestPlay.Ash, 500);
        var offers = await OffersAsync(target, 300, new() { [TestPlay.Ash] = 120 }, true, Run(1, 100));

        // Nothing lies between two ways alone.
        Assert.Equal([(TargetWay.Harvest, TargetStrategies.Cheapest), (TargetWay.Buy, TargetStrategies.Fastest)], offers.Select(offer => (offer.Way, offer.Strategies)));
    }

    [Fact]
    public async Task APriceMissingIsToldAndIsTheBestAtNothingButAlone()
    {
        var offers = await OffersAsync(new Target("a", TargetKind.Item, TestPlay.Ash, 500), 300, null, false);

        // The chestnuts have no price and nothing gives them: the craft is shown, its cost said to miss something.
        Assert.All(offers, offer => Assert.True(offer.IsCostPartial));
        Assert.DoesNotContain(offers, offer => offer.Strategies.HasFlag(TargetStrategies.Fastest) || offer.Strategies.HasFlag(TargetStrategies.Balanced));
    }
}
