using D3B.App.ViewModels.Jobs;
using D3B.Bot.Crafting;
using D3B.Bot.Tests.Runtime;

namespace D3B.App.Tests.ViewModels.Jobs;

/// <summary>What a craft is reckoned to cost (D787, D788): an amulet is three ashes, an ash two chestnuts.</summary>
public sealed class CraftReckonerTests : IAsyncDisposable
{
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private CraftReckoner Reckoner(Dictionary<int, long> prices, bool gathers = false, Dictionary<int, double>? rates = null)
    {
        return new CraftReckoner(_play.Tables, prices, null, null, null, (item, source) => gathers && item is TestPlay.Chestnut && source is CraftSource.Harvest, rates ?? []);
    }

    [Fact]
    public void AnIngredientCraftedFromCheaperOnesCostsWhatTheyDo()
    {
        Assert.Equal(60, Reckoner(new() { [TestPlay.Ash] = 120, [TestPlay.Chestnut] = 10 }).CraftCostOf(TestPlay.Amulet));
        Assert.Equal(360, Reckoner(new() { [TestPlay.Ash] = 120 }).CraftCostOf(TestPlay.Amulet));
        Assert.Null(Reckoner([]).CraftCostOf(TestPlay.Amulet));
    }

    [Fact]
    public void WhatIsGatheredIsNotPaidButKeepsItsValueAndItsTimeIsOnlyTheOneMeasured()
    {
        var prices = new Dictionary<int, long> { [TestPlay.Ash] = 120, [TestPlay.Chestnut] = 10 };
        var gathered = Reckoner(prices, true).Reckon(TestPlay.Amulet, 2, CraftPace.Cheapest)!;

        Assert.Equal((0, 120, 120), (gathered.ToPay, gathered.Kept, gathered.Cost));
        Assert.Null(gathered.Time);
        Assert.Equal(TimeSpan.FromMinutes(30), Reckoner(prices, true, new() { [TestPlay.Chestnut] = 24 }).Reckon(TestPlay.Amulet, 2, CraftPace.Cheapest)!.Time);
        Assert.Equal(720, Reckoner(prices, true).Reckon(TestPlay.Amulet, 2, CraftPace.Fastest)!.ToPay);
    }

    [Fact]
    public void AnUnknownPriceIsSaidNotCountedAsFree()
    {
        var reckoned = Reckoner([]).Reckon(TestPlay.Amulet, 1, CraftPace.Fastest)!;

        Assert.NotEmpty(reckoned.Unpriced);
        Assert.Equal(0, reckoned.ToPay);
    }
}
