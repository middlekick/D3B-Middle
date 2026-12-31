namespace D3B.Bot.Prices;

/// <summary>What others read an item at in the auction house, once they agree (D720).</summary>
/// <param name="Unit">The price of one object, in the lot it is cheapest in.</param>
/// <param name="ReadAt">When it was last read.</param>
/// <param name="Sources">How many said it.</param>
public readonly record struct SharedPrice(long Unit, DateTimeOffset ReadAt, int Sources);
