namespace D3B.Bot.Smithmagic;

/// <summary>Reads what no capture measured of a crush, from the runes themselves (D718).</summary>
internal static class CrushReader
{
    // Two readings of the coefficient are a hundred times apart: one further than this from what the runes weigh is not told.
    private const double MostApart = 0.9;

    /// <summary>Finds which number of a rune is its id, and which how many.</summary>
    /// <param name="runes">The three numbers of each rune.</param>
    /// <param name="isRune">Says whether an item is a rune.</param>
    /// <param name="gained">The runes that came into the bags, by item.</param>
    /// <returns>Where each number is, or <see langword="null"/> when that cannot be told.</returns>
    public static (int Id, int Count)? Order(IReadOnlyList<int[]> runes, Func<int, bool> isRune, IReadOnlyDictionary<int, int> gained)
    {
        for (var id = 0; id < 3; id++)
        {
            if (!runes.All(rune => isRune(rune[id])))
                continue;

            int[] others = [(id + 1) % 3, (id + 2) % 3];
            var matching = others.Where(count => IsGain(runes, id, count, gained)).ToList();

            if (matching is [var gain, ..])
                return (id, gain);

            var filled = others.Where(count => runes.Any(rune => rune[count] is not 0)).ToList();

            return filled is [var only] ? (id, only) : null;
        }

        return null;
    }

    /// <summary>Tells how much of a percent the coefficient the server said counts for: 1, or 100 when it says 1 for 100 %.</summary>
    /// <param name="said">What the server said.</param>
    /// <param name="share">What the runes weigh, over what the item would give at 100 %.</param>
    /// <returns>The scale, or <see langword="null"/> when the runes fit neither.</returns>
    public static double? Scale(double said, double share)
    {
        if (said <= 0 || share <= 0)
            return null;

        var (percent, whole) = (Math.Abs(Math.Log10(said / 100 / share)), Math.Abs(Math.Log10(said / share)));

        return Math.Min(percent, whole) > MostApart ? null : percent < whole ? 1 : 100;
    }

    private static bool IsGain(IReadOnlyList<int[]> runes, int id, int count, IReadOnlyDictionary<int, int> gained)
    {
        return runes.Count > 0 && runes.GroupBy(rune => rune[id]).All(group => gained.TryGetValue(group.Key, out var came) && came == group.Sum(rune => rune[count]));
    }
}
