namespace D3B.Bot.Crafting;

/// <summary>An item to get before a craft (D704).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Amount">How many the bags lack.</param>
/// <param name="Source">Where from; never <see cref="CraftSource.Craft"/>, whose ingredients are the needs.</param>
public readonly record struct CraftNeed(int ItemId, int Amount, CraftSource Source);
