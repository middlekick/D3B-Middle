using D3B.Data.Jobs;

namespace D3B.Bot.Prices;

/// <summary>What an item's ingredients cost (D685).</summary>
public static class CraftCost
{
    /// <summary>Adds up the average prices of an item's ingredients, all bought.</summary>
    /// <param name="recipes">What the professions craft.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="prices">The average prices, by item.</param>
    /// <returns>The cost of one craft, or <see langword="null"/> for an item nobody crafts or an ingredient whose price is not known.</returns>
    public static long? Of(RecipeCatalog recipes, int itemId, IReadOnlyDictionary<int, long> prices)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(prices);

        long cost = 0;

        // ponytail: every ingredient bought; the cheaper of buying and crafting it too would need the recipes followed down.
        foreach (var line in recipes.LinesOf(itemId))
        {
            if (prices.GetValueOrDefault(line.IngredientId) is not (> 0 and var price))
                return null;

            cost += price * line.Quantity;
        }

        return cost > 0 ? cost : null;
    }
}
