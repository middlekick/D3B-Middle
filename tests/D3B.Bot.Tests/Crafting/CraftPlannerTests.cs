using D3B.Bot.Crafting;
using D3B.Bot.Settings;
using D3B.Data.Jobs;

namespace D3B.Bot.Tests.Crafting;

public sealed class CraftPlannerTests
{
    private const int Bread = 1;
    private const int Flour = 2;
    private const int Wheat = 3;
    private const int Salt = 4;
    private const int Sieve = 5;

    // A bread is 2 flours and a salt, a flour 3 wheats, and a sieve needs itself.
    private static readonly RecipeCatalog _recipes = new(new RecipeLine[]
    {
        new(Bread, 28, Flour, 2, 27), new(Bread, 28, Salt, 1, 27), new(Flour, 28, Wheat, 3, 47), new(Sieve, 28, Sieve, 1, 47),
    });

    private static CraftPlanner Planner(CraftPace pace, Dictionary<int, long>? prices = null, params (int ItemId, CraftSource Source)[] offers)
    {
        return new CraftPlanner(
            _recipes,
            pace,
            (item, source) => source is CraftSource.Craft || offers.Contains((item, source)),
            (item, amount) => prices?.TryGetValue(item, out var price) is true ? price * amount : null);
    }

    [Fact]
    public void TheIngredientsAreCraftedBeforeWhatTheyMakeOutOfWhatTheStockLacks()
    {
        var plan = Planner(CraftPace.Cheapest, new() { [Salt] = 10 }, (Wheat, CraftSource.Harvest)).Make(Bread, 10, new Dictionary<int, int> { [Flour] = 5, [Wheat] = 20, [Bread] = 99 })!;

        Assert.Equal([new ItemAmount(Flour, 15), new ItemAmount(Bread, 10)], plan.Crafts);
        Assert.Equal([new CraftNeed(Wheat, 25, CraftSource.Harvest), new CraftNeed(Salt, 10, CraftSource.Buy)], plan.Needs);
        Assert.Equal([(Flour, 5), (Wheat, 20)], plan.Taken.Select(taken => (taken.Key, taken.Value)).Order());
        Assert.Equal(100, plan.Cost);
        Assert.False(plan.IsReady);
    }

    [Fact]
    public void TheCheapestPlanBuysTheIngredientThatCostsLessThanItsOwnAndTheFastestBuysAll()
    {
        var prices = new Dictionary<int, long> { [Flour] = 20, [Wheat] = 10, [Salt] = 1 };

        Assert.Equal([(Flour, 2), (Salt, 1)], Planner(CraftPace.Cheapest, prices).Make(Bread, 1, new Dictionary<int, int>())!.Needs.Select(need => (need.ItemId, need.Amount)));

        prices[Flour] = 40;
        Assert.Equal([(Wheat, 6), (Salt, 1)], Planner(CraftPace.Cheapest, prices).Make(Bread, 1, new Dictionary<int, int>())!.Needs.Select(need => (need.ItemId, need.Amount)));
        Assert.Equal([(Flour, 2), (Salt, 1)], Planner(CraftPace.Fastest, prices, (Wheat, CraftSource.Harvest)).Make(Bread, 1, new Dictionary<int, int>())!.Needs.Select(need => (need.ItemId, need.Amount)));
    }

    [Fact]
    public void TheDeepestItemNothingGivesIsSaid()
    {
        var planner = Planner(CraftPace.Cheapest, null, (Flour, CraftSource.Fight));

        // The flour is fought for, though its wheat cannot be had: the salt is what lacks.
        Assert.Null(planner.Make(Bread, 1, new Dictionary<int, int>()));
        Assert.Equal(Salt, planner.Missing);

        planner = Planner(CraftPace.Cheapest);
        Assert.Null(planner.Make(Bread, 1, new Dictionary<int, int>()));
        Assert.Equal(Wheat, planner.Missing);

        Assert.Null(planner.Make(Salt, 1, new Dictionary<int, int>()));
        Assert.Equal(Salt, planner.Missing);
    }

    [Fact]
    public void ARecipeThatComesBackToItselfIsNoWay()
    {
        var planner = Planner(CraftPace.Cheapest);

        Assert.Null(planner.Make(Sieve, 1, new Dictionary<int, int>()));
        Assert.Equal(Sieve, planner.Missing);
    }

    [Fact]
    public void TheBalancedPlanBuysWhatCostsLittleAndGetsTheRest()
    {
        // All bought, 1,005 kamas: the salt is under a tenth of it, the flour is most of it.
        var prices = new Dictionary<int, long> { [Flour] = 500, [Salt] = 5 };
        var planner = Planner(CraftPace.Balanced, prices, (Wheat, CraftSource.Harvest), (Salt, CraftSource.Harvest));

        Assert.Equal([new CraftNeed(Wheat, 6, CraftSource.Harvest), new CraftNeed(Salt, 1, CraftSource.Buy)], planner.Make(Bread, 1, new Dictionary<int, int>())!.Needs);

        prices[Salt] = 400;
        Assert.Equal([new CraftNeed(Wheat, 6, CraftSource.Harvest), new CraftNeed(Salt, 1, CraftSource.Harvest)], planner.Make(Bread, 1, new Dictionary<int, int>())!.Needs);
    }

    [Fact]
    public void TheTreeSaysWhatEachIngredientTakesHoldsAndComesFrom()
    {
        var root = Planner(CraftPace.Cheapest, new() { [Salt] = 10, [Wheat] = 2 }).Make(Bread, 10, new Dictionary<int, int> { [Flour] = 5, [Wheat] = 20 })!.Root;

        Assert.Equal((Bread, 10, 0, CraftSource.Craft, 150), (root.ItemId, root.Amount, root.Held, root.Source, root.Cost));

        var flour = root.Parts[0];

        Assert.Equal((Flour, 20, 5, CraftSource.Craft, 50), (flour.ItemId, flour.Amount, flour.Held, flour.Source, flour.Cost));
        Assert.Equal((Wheat, 45, 20, CraftSource.Buy, 50), (flour.Parts[0].ItemId, flour.Parts[0].Amount, flour.Parts[0].Held, flour.Parts[0].Source, flour.Parts[0].Cost));
        Assert.Equal((Salt, 10, 0, CraftSource.Buy, 100), (root.Parts[1].ItemId, root.Parts[1].Amount, root.Parts[1].Held, root.Parts[1].Source, root.Parts[1].Cost));
    }

    [Fact]
    public void WhatIsHeldAlreadyNeedsNothing()
    {
        var plan = Planner(CraftPace.Cheapest).Obtain(Salt, 3, new Dictionary<int, int> { [Salt] = 4 })!;

        Assert.True(plan.IsReady);
        Assert.Empty(plan.Crafts);
        Assert.Equal(3, plan.Taken[Salt]);
    }
}
