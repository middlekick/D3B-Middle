using D3B.Bot.Prices;
using D3B.Data.Jobs;

namespace D3B.Bot.Tests.Prices;

public sealed class CraftCostTests
{
    private static readonly RecipeCatalog _recipes = new(new RecipeLine[] { new(10, 1, 3, 2, 6), new(10, 1, 4, 5, 6) });

    [Fact]
    public void AnItemCostsItsIngredientsAtTheirAveragePrices()
    {
        Assert.Equal((2 * 100) + (5 * 7), CraftCost.Of(_recipes, 10, new Dictionary<int, long> { [3] = 100, [4] = 7 }));
    }

    [Fact]
    public void AnItemNobodyCraftsOrWithAnUnknownIngredientHasNoCost()
    {
        Assert.Null(CraftCost.Of(_recipes, 11, new Dictionary<int, long> { [3] = 100, [4] = 7 }));
        Assert.Null(CraftCost.Of(_recipes, 10, new Dictionary<int, long> { [3] = 100 }));
    }
}
