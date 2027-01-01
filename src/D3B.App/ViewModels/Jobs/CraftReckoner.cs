using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Jobs;

namespace D3B.App.ViewModels.Jobs;

/// <summary>Reckons what crafts take, cost and teach, for one character at the prices of now (D786 to D788).</summary>
internal sealed class CraftReckoner
{
    // So dear that an item without a price is bought only when nothing else gives it, and a sum of them still fits.
    private const long Unpriced = 10_000_000_000;

    private readonly GameTables _tables;
    private readonly IReadOnlyDictionary<int, long> _prices;
    private readonly CharacterState? _state;
    private readonly StockGuard? _guard;
    private readonly CraftBook? _crafts;
    private readonly Func<int, CraftSource, bool> _gives;
    private readonly IReadOnlyDictionary<int, double> _rates;
    private readonly Dictionary<int, long?> _costs = [];

    /// <summary>Initializes a new instance of the <see cref="CraftReckoner"/> class.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="prices">What one of each item is worth.</param>
    /// <param name="state">The character, or <see langword="null"/> for one that masters every profession and holds nothing.</param>
    /// <param name="guard">What may be used, or <see langword="null"/> for the bags alone.</param>
    /// <param name="crafts">What the crafts taught.</param>
    /// <param name="gives">Tells whether an item may be harvested or fought for.</param>
    /// <param name="rates">How many of each item an hour gave.</param>
    public CraftReckoner(GameTables tables, IReadOnlyDictionary<int, long> prices, CharacterState? state, StockGuard? guard, CraftBook? crafts, Func<int, CraftSource, bool> gives, IReadOnlyDictionary<int, double> rates)
    {
        _tables = tables;
        _prices = prices;
        _state = state;
        _guard = guard;
        _crafts = crafts;
        _gives = gives;
        _rates = rates;
    }

    /// <summary>Tells whether the character's professions make an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether they do.</returns>
    public bool MayCraft(int itemId)
    {
        return _tables.Recipes.LinesOf(itemId) is [var line, ..] && (_state is null || line.JobId is Job.Base || (_tables.Items.TryGetItem(itemId, out var item) && _state.Jobs.TryGetValue(line.JobId, out var job) && job.Level >= item.Level));
    }

    /// <summary>Gets the least one of an item's ingredients cost, each bought or crafted in its turn.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The kamas, or <see langword="null"/> without a recipe or a price.</returns>
    public long? CraftCostOf(int itemId)
    {
        if (_costs.TryGetValue(itemId, out var known))
            return known;

        // While it is reckoned: a recipe that comes back to its own item is no way to it.
        _costs[itemId] = null;

        long cost = 0;

        foreach (var line in _tables.Recipes.LinesOf(itemId).ToArray())
        {
            var crafted = MayCraft(line.IngredientId) ? CraftCostOf(line.IngredientId) : null;
            var bought = _prices.GetValueOrDefault(line.IngredientId) is > 0 and var price ? price : (long?)null;

            if ((crafted is null || bought < crafted ? bought : crafted) is not { } least)
                return null;

            cost += least * line.Quantity;
        }

        return _costs[itemId] = cost > 0 ? cost : null;
    }

    /// <summary>Gets what one craft of an item teaches.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="jobLevel">The profession's level.</param>
    /// <returns>The experience, and whether a craft of it was seen: else the rule's, which some items give less than.</returns>
    public (double Each, bool IsSeen) ExperienceOf(int itemId, int jobLevel)
    {
        if (!_tables.Items.TryGetItem(itemId, out var item))
            return (0, false);

        var rule = JobLearning.OfCraft(item.Level, jobLevel);

        return _crafts?.ShareOf(itemId, item.Level) is { } share ? (Math.Round(rule * share), true) : (Math.Floor(rule), false);
    }

    /// <summary>Gets how many of an item the character may use.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>How many.</returns>
    public int HeldOf(int itemId)
    {
        if (_state is null)
            return 0;

        var held = _guard is null
            ? _state.Inventory.Values.Where(stack => stack.ItemId == itemId && !stack.IsWorn).Sum(stack => (long)stack.Quantity)
            : Math.Min(_guard.Owned(_state, itemId), _guard.Spare(_state, itemId, StockUse.Craft, null));

        return (int)Math.Min(held, int.MaxValue);
    }

    /// <summary>Reckons a craft by one strategy.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="count">How many.</param>
    /// <param name="pace">The strategy.</param>
    /// <returns>What it takes, or <see langword="null"/> for an item without a recipe.</returns>
    public CraftReckoning? Reckon(int itemId, int count, CraftPace pace)
    {
        var stock = new Dictionary<int, int>();

        Fill(stock, itemId);

        bool Offers(int item, CraftSource source)
        {
            return item == itemId || (source is CraftSource.Craft ? MayCraft(item) : _gives(item, source)) && !IsProtected(item);
        }

        // An item without a price is bought only when there is no other way, and then said.
        var plan = new CraftPlanner(_tables.Recipes, pace, Offers, (item, amount) => _prices.GetValueOrDefault(item) is > 0 and var price ? price * amount : null).Make(itemId, count, stock)
            ?? new CraftPlanner(_tables.Recipes, pace, Offers, (item, amount) => (_prices.GetValueOrDefault(item) is > 0 and var price ? price : Unpriced) * amount).Make(itemId, count, stock);

        if (plan is null)
            return null;

        var gathered = plan.Needs.Where(need => need.Source is not CraftSource.Buy).ToList();
        var bought = plan.Needs.Where(need => need.Source is CraftSource.Buy).ToList();
        var hours = gathered.Select(need => _rates.GetValueOrDefault(need.ItemId) is > 0 and var rate ? need.Amount / rate : double.NaN).Sum();

        return new CraftReckoning(
            plan,
            bought.Sum(need => _prices.GetValueOrDefault(need.ItemId) * need.Amount),
            plan.Taken.Sum(taken => _prices.GetValueOrDefault(taken.Key) * taken.Value) + gathered.Sum(need => _prices.GetValueOrDefault(need.ItemId) * need.Amount),
            [.. bought.Select(need => need.ItemId).Where(id => _prices.GetValueOrDefault(id) <= 0)],
            double.IsNaN(hours) ? null : TimeSpan.FromHours(hours));
    }

    private bool IsProtected(int itemId)
    {
        return _state is not null && _guard?.IsProtected(_state, itemId) is true;
    }

    private void Fill(Dictionary<int, int> stock, int itemId)
    {
        foreach (var line in _tables.Recipes.LinesOf(itemId).ToArray())
        {
            if (stock.TryAdd(line.IngredientId, HeldOf(line.IngredientId)))
                Fill(stock, line.IngredientId);
        }
    }
}
