using D3B.Bot.Dungeons;
using D3B.Bot.Fights;
using D3B.Bot.Prices;

namespace D3B.App.ViewModels.Prices;

/// <summary>What the tries at a dungeon brought and cost, or what is missing to tell it (D776).</summary>
/// <param name="Tries">The tries, those stopped at the door aside.</param>
/// <param name="Counted">Those whose beginning was seen, which the kamas are reckoned on.</param>
/// <param name="Loot">What the fights gave, kamas and items.</param>
/// <param name="Keys">What the keys cost.</param>
/// <param name="Stones">What the soul stones cost.</param>
/// <param name="Captures">The stones filled.</param>
/// <param name="Souls">What the filled stones are worth, from their sales; <see langword="null"/> when none was seen sold.</param>
internal sealed record DungeonBalance(int Tries, int Counted, long Loot, long Keys, long Stones, int Captures, long? Souls)
{
    /// <summary>Gets the keys and stones without a price: the net is unknown with one.</summary>
    public IReadOnlyList<int> Unpriced { get; private init; } = [];

    /// <summary>Gets how many kinds of items given have no price: they count for nothing.</summary>
    public int UnpricedLoot { get; private init; }

    /// <summary>Gets how long a try gone through lasts on average.</summary>
    public TimeSpan? Lasts { get; private init; }

    /// <summary>Gets what is left without the filled stones.</summary>
    public long Known => Loot - Keys - Stones;

    /// <summary>Gets the net of a try; <see langword="null"/> when a price is missing or nothing was seen whole.</summary>
    public long? NetPerTry => Counted is 0 || Unpriced.Count > 0 || Souls is null ? null : (Known + Souls.Value) / Counted;

    /// <summary>Reckons the tries at one dungeon.</summary>
    /// <param name="passes">The tries.</param>
    /// <param name="prices">The server's prices.</param>
    /// <param name="soldFor">What a filled stone was sold for, by its item; <see langword="null"/> when never seen.</param>
    /// <returns>The balance.</returns>
    public static DungeonBalance Of(IEnumerable<DungeonPass> passes, PriceSheet prices, Func<int, long?> soldFor)
    {
        var tries = passes.Where(pass => pass.End is not DungeonPassEnd.Door).ToList();
        var whole = tries.Where(pass => pass.IsWhole).ToList();
        var spent = whole.SelectMany(pass => pass.Spent).ToList();
        var lasted = tries.Where(pass => pass.End is DungeonPassEnd.Done).Select(pass => pass.Lasted).OfType<TimeSpan>().ToList();
        var souls = whole.Sum(pass => CapturesOf(pass) * WorthOf(pass, soldFor));

        // A sum of nullable numbers leaves the missing ones out: one missing is all of it unknown.
        return new DungeonBalance(
            tries.Count,
            whole.Count,
            whole.Sum(pass => pass.Kamas) + prices.WorthOf(whole.SelectMany(pass => pass.Items)),
            prices.WorthOf(spent.Where(pair => !SoulCapture.Stones.ContainsKey(pair.Key))),
            prices.WorthOf(spent.Where(pair => SoulCapture.Stones.ContainsKey(pair.Key))),
            whole.Sum(CapturesOf),
            whole.Exists(pass => CapturesOf(pass) > 0 && WorthOf(pass, soldFor) is null) ? null : souls ?? 0)
        {
            Unpriced = [.. spent.Select(pair => pair.Key).Distinct().Where(item => prices.Prices.GetValueOrDefault(item) <= 0).Order()],
            UnpricedLoot = whole.SelectMany(pass => pass.Items.Keys).Distinct().Count(item => prices.Prices.GetValueOrDefault(item) <= 0),
            Lasts = lasted.Count > 0 ? TimeSpan.FromSeconds(lasted.Average(time => time.TotalSeconds)) : null,
        };
    }

    /// <summary>Counts the stones a try filled.</summary>
    /// <param name="pass">The try.</param>
    /// <returns>How many: a stone holds the souls of a whole group.</returns>
    public static int CapturesOf(DungeonPass pass)
    {
        return pass.Souls.IsEmpty ? 0 : (int)Math.Max(1, pass.Spent.Where(pair => SoulCapture.Stones.ContainsKey(pair.Key)).Sum(pair => pair.Value));
    }

    private static long? WorthOf(DungeonPass pass, Func<int, long?> soldFor)
    {
        var known = pass.SoulItems.Select(soldFor).ToList();

        return known.Count is 0 || known.Contains(null) ? null : (long)known.Average()!;
    }
}
