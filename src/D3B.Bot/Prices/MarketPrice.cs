using System.Collections.Immutable;

namespace D3B.Bot.Prices;

/// <summary>What an item truly sold at in the auction house, as it was last read there (D694).</summary>
/// <param name="ReadAt">When it was read.</param>
/// <param name="Lots">The lowest price of a whole lot of 1, 10, 100 and 1,000, in this order; 0 for a size nobody sold.</param>
public sealed record MarketPrice(DateTimeOffset ReadAt, ImmutableArray<long> Lots)
{
    /// <summary>The sizes of <see cref="Lots"/>, the same in every house.</summary>
    public static ImmutableArray<int> Sizes { get; } = [1, 10, 100, 1_000];

    /// <summary>Gets the price of one object in the lot it is cheapest in, 1 at least; <see langword="null"/> when nobody sold any.</summary>
    public long? Unit => Lots.Zip(Sizes).Where(lot => lot.First > 0).Select(lot => (long?)Math.Max(1, lot.First / lot.Second)).Min();
}
