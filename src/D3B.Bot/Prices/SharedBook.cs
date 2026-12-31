using System.Collections.Immutable;
using D3B.Bot.Auctions;

namespace D3B.Bot.Prices;

/// <summary>What others gave, by who gave it: prices and coefficients, believed only as far as they agree (D720).</summary>
/// <remarks>
/// A price far from the game's average, which the server itself says, is left out; without an average, one source is not
/// enough. Of three sources or more, those far from the middle one are left out. Two that contradict each other say nothing.
/// What the bot pays at most is reckoned on the game's average, never on these prices (D702).
/// </remarks>
public sealed class SharedBook
{
    // Of the owner's readings, a tenth were under 0.36 of the average, and up to twice above it (D694).
    private const double MostApart = 3;

    private ImmutableSortedDictionary<string, ShareFile> _sources = ImmutableSortedDictionary<string, ShareFile>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);

    /// <summary>Raised once a source was put or removed.</summary>
    public event Action? Changed;

    /// <summary>Gets what each gave, by name.</summary>
    public IReadOnlyDictionary<string, ShareFile> Sources => _sources;

    /// <summary>Gets when the last price given was read.</summary>
    public DateTimeOffset Latest { get; private set; }

    /// <summary>Finds what sources agree on.</summary>
    /// <param name="said">What each says, all above 0.</param>
    /// <returns>The value and how many said it, or <see langword="null"/> when they contradict each other.</returns>
    public static (double Value, int Sources)? Agreed(IReadOnlyList<double> said)
    {
        ArgumentNullException.ThrowIfNull(said);

        var sorted = said.Order().ToList();

        if (sorted.Count > 2)
        {
            var middle = sorted[sorted.Count / 2];

            sorted.RemoveAll(value => value > middle * MostApart || value * MostApart < middle);
        }

        return sorted.Count is 0 || (sorted.Count is 2 && sorted[1] > sorted[0] * MostApart)
            ? null
            : (sorted[(sorted.Count - 1) / 2], sorted.Count);
    }

    /// <summary>Puts what someone gave, in place of what it gave before.</summary>
    /// <param name="source">Who, in the player's words.</param>
    /// <param name="file">What it gave.</param>
    public void Put(string source, ShareFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        Change(sources => sources.SetItem(source, file));
    }

    /// <summary>Forgets what someone gave.</summary>
    /// <param name="source">Who.</param>
    public void Remove(string source)
    {
        Change(sources => sources.Remove(source));
    }

    /// <summary>Reckons the prices others agree on.</summary>
    /// <param name="server">The game server.</param>
    /// <param name="latest">When the last thing known was learned, which says how old a reading is.</param>
    /// <param name="averages">The game's averages, by item.</param>
    /// <returns>The prices, by item.</returns>
    public Dictionary<int, SharedPrice> PricesOf(int server, DateTimeOffset latest, IReadOnlyDictionary<int, long> averages)
    {
        ArgumentNullException.ThrowIfNull(averages);

        var agreed = new Dictionary<int, SharedPrice>();

        if (server is 0 || _sources.Count is 0)
            return agreed;

        var units = _sources
            .SelectMany(source => source.Value.Prices.Where(entry => entry.Server == server && latest - entry.Date < TimeSpan.FromDays(PriceBook.MarketDays)).Select(entry => (Source: source.Key, Entry: entry)))
            .GroupBy(read => (read.Entry.Item, read.Source))
            .Select(group => (group.Key.Item, Unit: group.Min(read => Math.Max(1, read.Entry.Price / read.Entry.Lot)), Date: group.Max(read => read.Entry.Date)));

        foreach (var group in units.GroupBy(unit => unit.Item))
        {
            var average = averages.GetValueOrDefault(group.Key);
            var plausible = average is 0 ? group.ToList() : [.. group.Where(unit => unit.Unit <= average * SellActivity.MostTimesAverage && unit.Unit * SellActivity.MostTimesAverage >= average)];

            if (Agreed([.. plausible.Select(unit => (double)unit.Unit)]) is { } value && (average is not 0 || value.Sources > 1))
                agreed[group.Key] = new SharedPrice((long)value.Value, plausible.Max(unit => unit.Date), value.Sources);
        }

        return agreed;
    }

    /// <summary>Reckons the coefficient others agree an item is crushed at.</summary>
    /// <param name="server">The game server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The coefficient, or <see langword="null"/> when nobody said it or they contradict each other.</returns>
    public SharedCrush? CrushOf(int server, int itemId)
    {
        if (server is 0)
            return null;

        var said = _sources.Values
            .Select(file => file.Crushes.Where(entry => entry.Server == server && entry.Item == itemId).OrderByDescending(entry => entry.Date).Cast<CrushEntry?>().FirstOrDefault())
            .OfType<CrushEntry>()
            .ToList();

        return Agreed([.. said.Select(entry => entry.Percent)]) is { } value ? new SharedCrush(value.Value, said.Max(entry => entry.Date), value.Sources) : null;
    }

    private void Change(Func<ImmutableSortedDictionary<string, ShareFile>, ImmutableSortedDictionary<string, ShareFile>> change)
    {
        ImmutableInterlocked.Update(ref _sources, change);
        Latest = _sources.Values.SelectMany(file => file.Prices).Select(entry => entry.Date).DefaultIfEmpty().Max();
        Changed?.Invoke();
    }
}
