using D3B.Bot.Breeding;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Breeding;

/// <summary>The way to a mount: who breeds, how many, how long and at what cost (D722).</summary>
public sealed class BreedingPlannerTests : IAsyncDisposable
{
    private const int Net = 32_521;

    private readonly TestPlay _play = new();
    private readonly Dictionary<int, long> _prices = new()
    {
        [Net] = 100,
        [TestPlay.FirstFuel] = 50,
        [TestPlay.FirstFuel + 1] = 50,
        [TestPlay.FirstFuel + 2] = 50,
        [TestPlay.FirstFuel + 3] = 80,
        [TestPlay.FirstFuel + 4] = 80,
        [TestPlay.FirstFuel + 5] = 80,
    };

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    internal static OwnedMount Owned(string id, int itemId, bool isMale = true, bool isSterile = false, int grown = 0, int love = 0, int serenity = 0, int paddock = 0)
    {
        return new OwnedMount(id, itemId, 1, isMale, isSterile, false, love, grown, grown, serenity, paddock);
    }

    private BreedingPlan Plan(int itemId, BreedingOptions options, params OwnedMount[] owned)
    {
        Assert.True(_play.Tables.Mounts.TryGetMount(itemId, out var mount));

        return new BreedingPlanner(_play.Tables).Plan(mount, 1, owned, _prices, options);
    }

    [Theory]
    [InlineData(1, 0, 0, true, 1)]
    [InlineData(2, 0, 0, true, 2)]
    [InlineData(3, 0, 0, true, 2)]
    [InlineData(4, 0, 0, true, 3)]
    [InlineData(4, 0, 0, false, 4)]
    [InlineData(2, 0, 1, true, 1)]
    [InlineData(2, 0, 3, true, 0)]
    [InlineData(5, 3, 0, true, 0)]
    [InlineData(5, 3, 0, false, 2)]
    [InlineData(0, 0, 0, true, 0)]
    public void MountsThatBredAreMadeIntoOnesThatBreedAgain(int uses, int fertile, int sterile, bool clones, int lacking)
    {
        Assert.Equal(lacking, BreedingPlanner.Lacking(uses, fertile, sterile, clones));
    }

    [Fact]
    public void EveryGenerationIsCountedDownToTheWildMountsWithItsTimeAndItsCost()
    {
        // Every birth is the one wanted: a gen 3 takes a gen 2 and a wild one, the gen 2 two wild ones.
        var plan = Plan(TestPlay.LastMount, new BreedingOptions { Chance = 100, Clones = false });

        Assert.Equal([1, 1, 2, 3], plan.Steps.Select(step => step.Mount.Generation));
        Assert.Equal((TestPlay.LastMount, 1L), (plan.Steps[^1].Mount.ItemId, plan.Steps[^1].Lacking));
        Assert.Equal((3, 2), (plan.Captures, plan.Matings));
        Assert.Equal(2, plan.Loads);

        // Twice 40,000 points, 10 each 10 seconds.
        Assert.Equal(TimeSpan.FromSeconds(80_000), plan.Duration);
        Assert.Equal([(TestPlay.FirstFuel, 20L), (TestPlay.FirstFuel + 1, 20L), (TestPlay.FirstFuel + 2, 20L)], plan.Fuels.Select(fuel => (fuel.Fuel.ItemId, fuel.Count)));
        Assert.Equal((3 * 20 * 50, 300, 0, 0), (plan.FuelCost, plan.NetCost, plan.MountCost, plan.Unpriced));
        Assert.False(plan.IsDone);
    }

    [Fact]
    public void AFullerGaugeIsFasterButMustBeFilledFirst()
    {
        var plan = Plan(TestPlay.BredMount, new BreedingOptions { Chance = 100, Tier = 1 });

        Assert.Equal(TimeSpan.FromSeconds(20_000), plan.Duration);
        Assert.Equal([(TestPlay.FirstFuel, 40L), (TestPlay.FirstFuel + 1, 40L), (TestPlay.FirstFuel + 2, 40L), (TestPlay.FirstFuel + 3, 10L), (TestPlay.FirstFuel + 4, 10L), (TestPlay.FirstFuel + 5, 10L)], plan.Fuels.OrderBy(fuel => fuel.Fuel.ItemId).Select(fuel => (fuel.Fuel.ItemId, fuel.Count)));
    }

    [Fact]
    public void WhatIsOwnedIsNotObtainedAgainAndASmallerChanceTakesMoreMatings()
    {
        var plan = Plan(TestPlay.BredMount, new BreedingOptions { Chance = 25 }, Owned("a", TestPlay.WildMount), Owned("b", TestPlay.WildMount), Owned("c", TestPlay.OtherWildMount, isSterile: true));

        // Four matings: three of each breed five times, two of the first are owned; two more with one that bred breed four times.
        Assert.Equal(4, plan.Matings);
        Assert.Equal([1L, 2L], plan.Steps.Where(step => step.Mount.IsWild).OrderBy(step => step.Mount.ItemId).Select(step => step.Lacking));
        Assert.True(Plan(TestPlay.BredMount, new BreedingOptions(), Owned("d", TestPlay.BredMount, isSterile: true)).IsDone);
    }

    [Fact]
    public void AMountIsBoughtOnlyWhenToldToAndCheaper()
    {
        _prices[TestPlay.BredMount] = 10;
        _prices[TestPlay.OtherWildMount] = 5_000;

        Assert.Equal(0, Plan(TestPlay.LastMount, new BreedingOptions()).MountCost);

        var plan = Plan(TestPlay.LastMount, new BreedingOptions { Chance = 100, Buys = true });

        Assert.Equal((10, 100), (plan.MountCost, plan.NetCost));
        Assert.DoesNotContain(plan.Steps, step => step.Mount.ItemId is TestPlay.WildMount);
    }

    [Fact]
    public void WhatHasNoPriceIsSaidRatherThanCountedFree()
    {
        _prices.Clear();

        var plan = Plan(TestPlay.BredMount, new BreedingOptions());

        Assert.Equal((0, 4), (plan.Cost, plan.Unpriced));
    }
}
