using D3B.Bot.Crafting;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Data.Jobs;
using D3B.Storage.Ledgers;

namespace D3B.App.ViewModels.Jobs;

/// <summary>What an item really cost: the last purchase of it, else the day's average price (D789).</summary>
internal sealed class PaidPrices
{
    private static readonly TimeSpan _recent = TimeSpan.FromDays(7);

    private readonly PriceBook _prices;
    private readonly ILookup<(int Server, int Item), KeptOperation> _bought;

    /// <summary>Initializes a new instance of the <see cref="PaidPrices"/> class.</summary>
    /// <param name="operations">The ledger, or <see langword="null"/> without one.</param>
    /// <param name="prices">The prices.</param>
    public PaidPrices(OperationBook? operations, PriceBook prices)
    {
        _prices = prices;

        // The latest first, as the book gives them.
        _bought = (operations?.Operations ?? []).Where(operation => operation is { Nature: KamasNature.Purchase, ItemId: not null, Quantity: > 0, Amount: < 0 }).ToLookup(operation => (operation.ServerId, operation.ItemId!.Value));
    }

    /// <summary>Tells what one of an item cost at a moment.</summary>
    /// <param name="server">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="at">The moment.</param>
    /// <returns>The kamas, and whether they were paid; <see langword="null"/> when nothing tells.</returns>
    public (double Price, bool IsPaid)? Of(int server, int itemId, DateTimeOffset at)
    {
        if (_bought[(server, itemId)].FirstOrDefault(operation => operation.At <= at && operation.At >= at - _recent) is { } bought)
            return (-bought.Amount / (double)bought.Quantity, true);

        return Average(server, itemId, at) is { } average ? (average, false) : null;
    }

    /// <summary>Tells what one of an item used at a moment had cost: bought, else crafted from ingredients that cost theirs, else its average price (D791).</summary>
    /// <param name="server">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="at">The moment.</param>
    /// <param name="recipes">The recipes.</param>
    /// <param name="crafts">The crafts made, or <see langword="null"/> without them.</param>
    /// <returns>The kamas, and whether they were all paid; <see langword="null"/> when nothing tells.</returns>
    public (double Price, bool IsPaid)? CostOf(int server, int itemId, DateTimeOffset at, RecipeCatalog recipes, CraftBook? crafts)
    {
        var known = Of(server, itemId, at);

        if (known is { IsPaid: true } || crafts?.All.LastOrDefault(craft => craft.ServerId == server && craft.ItemId == itemId && craft.At <= at && craft.At >= at - _recent) is not { } made)
            return known;

        var parts = recipes.LinesOf(itemId).ToArray().Select(line => (line.Quantity, Cost: Of(server, line.IngredientId, made.At))).ToList();

        return parts.Count > 0 && parts.TrueForAll(part => part.Cost is not null)
            ? (parts.Sum(part => part.Cost!.Value.Price * part.Quantity), parts.TrueForAll(part => part.Cost!.Value.IsPaid))
            : known;
    }

    /// <summary>Gets an item's average price on a day.</summary>
    /// <param name="server">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="at">A moment of the day.</param>
    /// <returns>The kamas, or <see langword="null"/> when they were not read.</returns>
    public long? Average(int server, int itemId, DateTimeOffset at)
    {
        var day = DateOnly.FromDateTime(at.LocalDateTime);

        // The last one read by then: the game tells its averages once a day.
        return _prices.AveragesOf(itemId, server).LastOrDefault(known => known.Day <= day && known.Day >= day.AddDays(-_recent.Days)) is { Price: > 0 } known ? known.Price : null;
    }
}
