using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace D3B.Bot.Quests;

/// <summary>What the bot keeps of a quest's guide: where it leads, whom it names there and what it says to bring, never its text (D663).</summary>
/// <param name="Link">The page, which the panel opens.</param>
/// <param name="Stops">The positions, in the order of the text; the first is where the quest starts.</param>
/// <param name="ToBring">The items to bring, by the game's ids, with how many.</param>
public sealed partial record GuidePage(Uri Link, ImmutableArray<GuideStop> Stops, ImmutableArray<(int ItemId, int Quantity)> ToBring)
{
    /// <summary>Gets its walkthrough, a sentence a step (D677).</summary>
    public ImmutableArray<GuideStep> Steps { get; init; } = [];

    private const int ShortestName = 4;
    private const int MostToBring = 20;
    private const int LongestLine = 90;

    /// <summary>Writes a text without accents nor capitals, a character for a character, so that a place in one is a place in the other.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The folded text.</returns>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return string.Create(text.Length, text, static (folded, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                var letter = char.ToLowerInvariant(source[index]);

                folded[index] = letter < 128 ? letter : letter is '’' ? '\'' : letter is '\u00a0' ? ' ' : letter.ToString().Normalize(NormalizationForm.FormD)[0];
            }
        });
    }

    /// <summary>Reads a page.</summary>
    /// <param name="link">Its address.</param>
    /// <param name="html">What the site answered.</param>
    /// <param name="npcs">The NPCs' ids, by their folded names.</param>
    /// <param name="items">The items' ids, by their folded names.</param>
    /// <param name="reader">Who reads its sentences.</param>
    /// <returns>What is kept of it.</returns>
    public static GuidePage Read(Uri link, string html, IReadOnlyDictionary<string, int[]> npcs, IReadOnlyDictionary<string, int> items, QuestReader reader)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(npcs);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(reader);

        var plain = WebUtility.HtmlDecode(Tag().Replace(Break().Replace(Hidden().Replace(html, " "), "\n"), ""));
        var text = Fold(plain);
        var positions = Position().Matches(text);

        // What is said of a position comes after it, or before it in the same sentence: "parlez à Untel en [3,4]".
        var starts = positions.Select((position, index) => Math.Max(index > 0 ? positions[index - 1].Index + positions[index - 1].Length : 0, position.Index is 0 ? 0 : text.LastIndexOfAny(['.', '\n'], position.Index - 1) + 1)).ToArray();
        var named = positions.Select(_ => new HashSet<int>()).ToArray();

        if (positions.Count > 0)
        {
            foreach (var (name, ids) in npcs)
            {
                if (name.Length < ShortestName)
                    continue;

                for (var at = text.IndexOf(name, starts[0], StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + name.Length, StringComparison.Ordinal))
                {
                    if (IsWord(text, at, name.Length))
                        named[Array.FindLastIndex(starts, start => start <= at)].UnionWith(ids);
                }
            }
        }

        return new GuidePage(
            link,
            [.. positions.Select((position, index) => new GuideStop(Number(position.Groups[1]), Number(position.Groups[2]), named[index].ToFrozenSet()))],
            Bring(text, items))
        {
            Steps = reader.StepsOf(plain),
        };
    }

    /// <summary>Gets the positions a text names, in order.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The positions.</returns>
    internal static List<(int X, int Y)> PositionsIn(string text)
    {
        return [.. Position().Matches(text).Select(position => (Number(position.Groups[1]), Number(position.Groups[2])))];
    }

    private static int Number(Group group)
    {
        return int.Parse(group.ValueSpan, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    }

    private static bool IsWord(string text, int at, int length)
    {
        return (at is 0 || !char.IsLetterOrDigit(text[at - 1])) && (at + length == text.Length || !char.IsLetterOrDigit(text[at + length]));
    }

    // The list under "À prévoir" holds a line an item, its quantity first: the first long line after it is the walkthrough's.
    private static ImmutableArray<(int ItemId, int Quantity)> Bring(string text, IReadOnlyDictionary<string, int> items)
    {
        var from = text.IndexOf("a prevoir", StringComparison.Ordinal);

        if (from < 0)
            return [];

        var found = new Dictionary<int, int>();

        foreach (var line in text[from..].Split('\n').Skip(1).Select(line => line.Trim()).Where(line => line.Length > 0).Take(MostToBring).TakeWhile(line => line.Length <= LongestLine && !Position().IsMatch(line)))
        {
            var read = Quantity().Match(line);

            if (read.Success && items.TryGetValue(read.Groups[2].Value.Trim(' ', '.', ',', ';', ':'), out var item))
                found.TryAdd(item, read.Groups[1].Success ? Math.Max(1, Number(read.Groups[1])) : 1);
        }

        return [.. found.Select(pair => (pair.Key, pair.Value))];
    }

    [GeneratedRegex(@"<(script|style|head)\b.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase, 1_000)]
    private static partial Regex Hidden();

    [GeneratedRegex(@"<br\s*/?>|</?(p|li|ul|ol|div|h\d|tr)\b[^>]*>", RegexOptions.IgnoreCase, 1_000)]
    private static partial Regex Break();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 1_000)]
    private static partial Regex Tag();

    // The site marks some positions, "[3,-14!]" for one.
    [GeneratedRegex(@"\[\s*(-?\d{1,3})\s*[,;]\s*(-?\d{1,3})\s*!?\s*\]", RegexOptions.None, 1_000)]
    internal static partial Regex Position();

    [GeneratedRegex(@"^\W*(?:(\d{1,4})\s*(?:x\s|×)?)?\s*(.+)$", RegexOptions.None, 1_000)]
    private static partial Regex Quantity();
}
