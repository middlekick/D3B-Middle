namespace D3B.Storage.Stocks;

/// <summary>What a day's wealth was made of, which the next day's is compared with (D748).</summary>
/// <param name="Places">The places known, written as text.</param>
/// <param name="Items">How many of each item.</param>
/// <param name="Prices">The price each was counted at.</param>
internal sealed record WealthDetail(HashSet<string> Places, Dictionary<int, long> Items, Dictionary<int, long> Prices);
