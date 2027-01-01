using System.Globalization;
using System.Text.RegularExpressions;
using D3B.Bot.Crafting;
using D3B.Data;
using D3B.Studio.Targets;

namespace D3B.App.ViewModels.Targets;

/// <summary>Reads a text as results, one a line (D829): "3 x Frêne", "Gelano", "Bûcheron 60", "niveau 120", "1 000 000 kamas".</summary>
internal sealed partial class SetReader
{
    /// <summary>The most results of a set.</summary>
    public const int MostSteps = 40;

    private const int MostAmount = 100_000_000;

    private readonly Dictionary<string, int> _items;
    private readonly Dictionary<string, int> _jobs;
    private readonly CompareInfo _compare;

    /// <summary>Initializes a new instance of the <see cref="SetReader"/> class.</summary>
    /// <param name="tables">The client's tables.</param>
    /// <param name="itemName">Names an item, in the app's language.</param>
    /// <param name="text">Reads one of the client's texts, by its id and the thing's.</param>
    /// <param name="culture">The app's language.</param>
    public SetReader(GameTables tables, Func<int, string> itemName, Func<int, int, string> text, CultureInfo culture)
    {
        // Accents, capitals and the two apostrophes are written as one likes.
        _compare = culture.CompareInfo;
        _items = new(_compare.GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreSymbols));
        _jobs = new(_items.Comparer);

        foreach (var item in tables.Items.Items.Span)
            _items.TryAdd(itemName(item.Id), item.Id);

        foreach (var job in tables.Jobs.Jobs.Span)
            _jobs.TryAdd(text(job.NameId, job.Id), job.Id);
    }

    [GeneratedRegex(@"^(?<count>\d[\d\s.,]*)\s*[x×*]?\s+(?<name>\D.*)$|^(?<name>.+?)\s*[x×*]?\s*(?<count>\d[\d\s.,]*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Counted();

    /// <summary>Reads a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The results, those said twice added up, and the lines nothing matches.</returns>
    public (IReadOnlyList<Target> Steps, IReadOnlyList<string> Unknown) Read(string text)
    {
        var steps = new List<Target>();
        var unknown = new List<string>();

        foreach (var line in text.Split('\n').Select(line => line.Trim().TrimStart('-', '•', '·').Trim()).Where(line => line.Length > 0))
        {
            if (ReadLine(line) is not { } step)
            {
                unknown.Add(line);
            }
            else if (steps.FindIndex(other => other.Kind == step.Kind && other.ThingId == step.ThingId) is var known and >= 0)
            {
                // Two rings of a name are two; a level or a sum said twice is the highest.
                steps[known] = steps[known] with { Amount = step.IsItem ? Math.Min(MostAmount, steps[known].Amount + step.Amount) : Math.Max(steps[known].Amount, step.Amount) };
            }
            else
            {
                steps.Add(step);
            }
        }

        return ([.. steps.Take(MostSteps)], unknown);
    }

    private static Target Make(TargetKind kind, int thingId, int amount)
    {
        return new Target($"{kind}-{thingId}", kind, thingId, amount);
    }

    private Target? ReadLine(string line)
    {
        // Whole first: some names end with a number.
        if (_items.TryGetValue(line, out var whole))
            return Make(TargetKind.Item, whole, 1);

        if (Counted().Match(line) is not { Success: true } match)
            return null;

        var name = match.Groups["name"].Value.Trim();

        if (!int.TryParse(string.Concat(match.Groups["count"].Value.Where(char.IsAsciiDigit)), NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count is < 1 or > MostAmount)
            return null;

        return _items.TryGetValue(name, out var item) ? Make(TargetKind.Item, item, count)
            : _jobs.TryGetValue(name, out var job) ? count <= JobLearning.HighestLevel ? Make(TargetKind.Job, job, count) : null
            : Is(name, "kamas", "kama") ? Make(TargetKind.Kamas, 0, count)
            : Is(name, "niveau", "level", "nivel") && count <= JobLearning.HighestLevel ? Make(TargetKind.Level, 0, count)
            : null;
    }

    private bool Is(string name, params ReadOnlySpan<string> words)
    {
        foreach (var word in words)
        {
            if (_compare.Compare(name, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) is 0)
                return true;
        }

        return false;
    }
}
