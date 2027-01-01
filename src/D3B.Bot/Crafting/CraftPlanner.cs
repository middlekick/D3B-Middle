using System.Collections.Immutable;
using D3B.Bot.Settings;
using D3B.Data.Jobs;

namespace D3B.Bot.Crafting;

/// <summary>Plans how to get an item: down its recipe, and its ingredients' own, to what the stock holds and what can be had (D704).</summary>
/// <remarks>It asks nothing and knows no game: what may be crafted, gathered, fought for or bought is told by whoever plans.</remarks>
public sealed class CraftPlanner
{
    /// <summary>The share of all bought an ingredient costs at most to be bought by <see cref="CraftPace.Balanced"/>, in percent (D788).</summary>
    public const int LittlePercent = 10;

    private readonly RecipeCatalog _recipes;
    private readonly CraftPace _pace;
    private readonly Func<int, CraftSource, bool> _offers;
    private readonly Func<int, int, long?> _priceOf;
    private long _little;

    /// <summary>Gets the item that kept the last plan from being, the deepest one: nothing gives it.</summary>
    public int Missing { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="CraftPlanner"/> class.</summary>
    /// <param name="recipes">What the professions craft.</param>
    /// <param name="pace">What the ingredients are chosen for.</param>
    /// <param name="offers">Tells whether an item may be crafted, harvested or fought for.</param>
    /// <param name="priceOf">Tells what so many of an item cost, about; <see langword="null"/> when they may not be bought.</param>
    public CraftPlanner(RecipeCatalog recipes, CraftPace pace, Func<int, CraftSource, bool> offers, Func<int, int, long?> priceOf)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(priceOf);

        _recipes = recipes;
        _pace = pace;
        _offers = offers;
        _priceOf = priceOf;
    }

    /// <summary>Plans the craft of an item, whatever the stock holds of it.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="count">How many.</param>
    /// <param name="stock">What may be taken, by item.</param>
    /// <returns>The plan, or <see langword="null"/> when the item cannot be crafted: <see cref="Missing"/> says for want of what.</returns>
    public CraftPlan? Make(int itemId, int count, IReadOnlyDictionary<int, int> stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        Missing = 0;
        _little = LittleOf(planner => planner.Make(itemId, count, stock));

        return PlanOf(itemId, Craft(itemId, count, stock.ToImmutableDictionary(), []));
    }

    /// <summary>Plans how to hold so many of an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="amount">How many, those of the stock included.</param>
    /// <param name="stock">What may be taken, by item.</param>
    /// <returns>The plan, or <see langword="null"/> when the item cannot be had: <see cref="Missing"/> says for want of what.</returns>
    public CraftPlan? Obtain(int itemId, int amount, IReadOnlyDictionary<int, int> stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        Missing = 0;
        _little = LittleOf(planner => planner.Obtain(itemId, amount, stock));

        return PlanOf(itemId, Get(itemId, amount, stock.ToImmutableDictionary(), []));
    }

    private static int RankOf(CraftSource source)
    {
        return source switch
        {
            CraftSource.Buy => 0,
            CraftSource.Craft => 1,
            CraftSource.Harvest => 2,
            _ => 3,
        };
    }

    private long LittleOf(Func<CraftPlanner, CraftPlan?> plan)
    {
        return _pace is CraftPace.Balanced && plan(new CraftPlanner(_recipes, CraftPace.Fastest, _offers, _priceOf)) is { } bought ? bought.Cost * LittlePercent / 100 : 0;
    }

    private long OrderOf(CraftSource source, long cost)
    {
        return _pace is CraftPace.Fastest ? RankOf(source) : source is CraftSource.Buy && cost <= _little ? -1 : cost;
    }

    private CraftPlan? PlanOf(int itemId, Branch? branch)
    {
        if (branch is null)
        {
            Missing = Missing is 0 ? itemId : Missing;

            return null;
        }

        return new CraftPlan(
            branch.Taken.GroupBy(taken => taken.ItemId).ToDictionary(item => item.Key, item => item.Sum(taken => taken.Amount)),
            [.. branch.Needs.GroupBy(need => (need.ItemId, need.Source)).Select(need => new CraftNeed(need.Key.ItemId, need.Sum(part => part.Amount), need.Key.Source))],
            branch.Crafts,
            branch.Cost)
        {
            Root = branch.Node,
        };
    }

    private Branch? Get(int itemId, int amount, ImmutableDictionary<int, int> stock, ImmutableHashSet<int> above)
    {
        var held = Math.Min(amount, stock.GetValueOrDefault(itemId));
        var taken = held > 0 ? [new ItemAmount(itemId, held)] : ImmutableList<ItemAmount>.Empty;
        var left = amount - held;

        stock = stock.SetItem(itemId, stock.GetValueOrDefault(itemId) - held);

        if (left is 0)
            return new Branch(stock, taken, [], [], 0, new CraftNode(itemId, amount, held, null, 0, []));

        var missing = Missing;

        var best = Enum.GetValues<CraftSource>()
            .Select(source => (Source: source, Branch: Take(source)))
            .Where(option => option.Branch is not null)
            .OrderBy(option => OrderOf(option.Source, option.Branch!.Cost))
            .ThenBy(option => option.Source)
            .Select(option => option.Branch)
            .FirstOrDefault();

        // The deepest item nothing gives is said, and none a way not taken lacked.
        Missing = best is not null ? missing : Missing is 0 ? itemId : Missing;

        return best is null ? null : best with { Taken = [.. taken, .. best.Taken], Node = best.Node with { Amount = amount, Held = held } };

        Branch? Take(CraftSource source)
        {
            switch (source)
            {
                case CraftSource.Craft:
                    return Craft(itemId, left, stock, above);
                case CraftSource.Buy:
                    return _priceOf(itemId, left) is { } price ? Leaf(price) : null;
                default:
                    return _offers(itemId, source) ? Leaf(0) : null;
            }

            Branch Leaf(long cost)
            {
                return new Branch(stock, [], [new CraftNeed(itemId, left, source)], [], cost, new CraftNode(itemId, left, 0, source, cost, []));
            }
        }
    }

    // Ingredient after ingredient, each taking of what those before left; a recipe that comes back to an item above it is no way to it.
    private Branch? Craft(int itemId, int count, ImmutableDictionary<int, int> stock, ImmutableHashSet<int> above)
    {
        var lines = _recipes.LinesOf(itemId).ToArray();

        if (lines.Length is 0 || above.Contains(itemId) || !_offers(itemId, CraftSource.Craft))
        {
            return null;
        }

        var whole = new Branch(stock, [], [], [], 0, new CraftNode(itemId, count, 0, CraftSource.Craft, 0, []));

        foreach (var line in lines)
        {
            if (Get(line.IngredientId, line.Quantity * count, whole.Stock, above.Add(itemId)) is not { } part)
                return null;

            whole = new Branch(part.Stock, whole.Taken.AddRange(part.Taken), whole.Needs.AddRange(part.Needs), whole.Crafts.AddRange(part.Crafts), whole.Cost + part.Cost, whole.Node with { Cost = whole.Cost + part.Cost, Parts = [.. whole.Node.Parts, part.Node] });
        }

        return whole with { Crafts = whole.Crafts.Add(new ItemAmount(itemId, count)) };
    }

    private sealed record Branch(ImmutableDictionary<int, int> Stock, ImmutableList<ItemAmount> Taken, ImmutableList<CraftNeed> Needs, ImmutableList<ItemAmount> Crafts, long Cost, CraftNode Node);
}
