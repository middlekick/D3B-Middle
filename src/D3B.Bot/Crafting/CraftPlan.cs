using D3B.Bot.Settings;

namespace D3B.Bot.Crafting;

/// <summary>What gets an item: what to take, what to get, then what to craft, in this order (D704).</summary>
/// <param name="Taken">What is taken of the stock, by item.</param>
/// <param name="Needs">What the stock lacks.</param>
/// <param name="Crafts">What is crafted, and how many times, the ingredients before what they make.</param>
/// <param name="Cost">The kamas what is bought costs, about.</param>
public sealed record CraftPlan(IReadOnlyDictionary<int, int> Taken, IReadOnlyList<CraftNeed> Needs, IReadOnlyList<ItemAmount> Crafts, long Cost)
{
    /// <summary>Gets whether the stock holds all it takes: only crafts are left, or nothing.</summary>
    public bool IsReady => Needs.Count is 0;

    /// <summary>Gets the item asked for, and all it is made of (D787).</summary>
    public required CraftNode Root { get; init; }
}
