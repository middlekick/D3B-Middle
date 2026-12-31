using System.Collections.Frozen;

namespace D3B.Bot.Stocks;

/// <summary>What a place held when it was last seen (D747).</summary>
/// <param name="Key">The place.</param>
/// <param name="Items">How many of each item.</param>
/// <param name="Kamas">The kamas it held, or <see langword="null"/> when what showed its objects did not say.</param>
/// <param name="At">When.</param>
public sealed record KnownStock(StockKey Key, FrozenDictionary<int, long> Items, long? Kamas, DateTimeOffset At);
