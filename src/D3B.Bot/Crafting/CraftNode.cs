namespace D3B.Bot.Crafting;

/// <summary>An item of a craft's tree: how many it takes, and where they come from (D787).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Amount">How many.</param>
/// <param name="Held">How many of them the stock gives.</param>
/// <param name="Source">Where the others come from, or <see langword="null"/> when the stock gives all.</param>
/// <param name="Cost">What buying what it lacks costs, its ingredients' included.</param>
/// <param name="Parts">What the others are crafted out of.</param>
public sealed record CraftNode(int ItemId, int Amount, int Held, CraftSource? Source, long Cost, IReadOnlyList<CraftNode> Parts);
