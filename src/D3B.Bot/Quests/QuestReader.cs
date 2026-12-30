using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.Texts;

namespace D3B.Bot.Quests;

/// <summary>Reads what the quests' texts name: the game's own for each objective, and the guide's sentences, matched to them (D677).</summary>
/// <remarks>
/// More than one objective in three is a text alone, "kill about ten larvae" for one: its words say whom to beat or to meet. The guide tells a
/// quest in the order of its objectives, so that each is given the sentence that shares the most with it, none before the last one's.
/// </remarks>
public sealed partial class QuestReader
{
    private const string Language = "fr";
    private const int ShortestName = 4;
    private const int ShortestWord = 3;

    // What a named NPC, monster or place is worth beside the shared words, whose rarest weighs some 3.
    private const double Named = 6;

    private static readonly FrozenSet<string> _fights = new[]
    {
        "tuer", "tuez", "vaincre", "vainquez", "combattre", "combattez", "combat", "affronter", "affrontez", "eliminer", "eliminez", "neutraliser", "neutralisez",
        "abattre", "abattez", "battre", "battez", "terrasser", "terrassez", "exterminer", "debarrasser", "massacrer", "defaire", "occire", "chasser",
    }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> _common = new[]
    {
        "les", "des", "une", "aux", "par", "pour", "dans", "avec", "sur", "vou", "votre", "vos", "son", "ses", "leur", "que", "qui", "est", "ete", "puis", "afin",
        "cette", "ce", "fois", "il", "elle", "faut", "donc", "alor", "ensuite", "aller", "allez", "rendre", "rendez", "parler", "parlez", "quete", "position",
    }.ToFrozenSet(StringComparer.Ordinal);

    private readonly GameTables _tables;
    private readonly GameTexts _texts;
    private readonly Lazy<FrozenDictionary<string, Name[]>> _npcs;
    private readonly Lazy<FrozenDictionary<string, Name[]>> _monsters;
    private readonly Lazy<FrozenDictionary<string, Name[]>> _items;

    /// <summary>Initializes a new instance of the <see cref="QuestReader"/> class.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="texts">The pack's texts, read in French as the guide's are.</param>
    public QuestReader(GameTables tables, GameTexts texts)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(texts);

        _tables = tables;
        _texts = texts;
        _npcs = new(() => Index(_tables.Npcs.Npcs.ToArray().Select(npc => (npc.Id, npc.NameId))));
        _monsters = new(() => Index(_tables.Monsters.Monsters.ToArray().Select(monster => (monster.Id, monster.NameId))));
        _items = new(() => Index(_tables.Items.Items.ToArray().Select(item => (item.Id, item.NameId))));
    }

    /// <summary>Cuts a text into its words, without accents, capitals nor plurals.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The words, in order.</returns>
    public static string[] WordsOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return [.. Word().Matches(GuidePage.Fold(text.Replace("œ", "oe", StringComparison.OrdinalIgnoreCase))).Select(match => match.Value is { Length: > ShortestWord } word && word[^1] is 's' or 'x' ? match.Value[..^1] : match.Value)];
    }

    private static List<(int At, int Length, int[] Ids)> NamedIn(string[] words, FrozenDictionary<string, Name[]> names, bool byFamily)
    {
        var found = new List<(int, int, int[])>();

        for (var at = 0; at < words.Length; at++)
        {
            if (!names.TryGetValue(words[at], out var sharing))
                continue;

            var length = sharing.Where(name => words.AsSpan(at).StartsWith(name.Words)).Select(name => name.Words.Length).DefaultIfEmpty().Max();

            if (length > 0)
            {
                found.Add((at, length, [.. sharing.Where(name => name.Words.Length == length && words.AsSpan(at).StartsWith(name.Words)).Select(name => name.Id)]));
                at += length - 1;
            }
            else if (byFamily && words[at].Length >= ShortestName)
            {
                found.Add((at, 1, [.. sharing.Select(name => name.Id)]));
            }
        }

        return found;
    }

    // Each objective's step, none before that of the one before it, so that what they share weighs the most; -1 for one that shares nothing.
    private static int[] Align(double[][] scores, int steps)
    {
        var from = new int[scores.Length][];
        var best = new double[steps];

        for (var objective = 0; objective < scores.Length; objective++)
        {
            from[objective] = new int[steps];

            var most = 0;

            for (var step = 0; step < steps; step++)
            {
                if (best[step] > best[most])
                    most = step;

                from[objective][step] = most;
            }

            var reached = from[objective].Select((before, step) => best[before] + scores[objective][step]).ToArray();

            best = reached;
        }

        var aligned = new int[scores.Length];
        var at = best.Length is 0 ? 0 : Array.IndexOf(best, best.Max());

        for (var objective = scores.Length - 1; objective >= 0; objective--)
        {
            aligned[objective] = scores[objective][at] > 0 ? at : -1;
            at = from[objective][at];
        }

        return aligned;
    }

    /// <summary>Reads a guide's text as its sentences.</summary>
    /// <param name="text">The page's text, its paragraphs on lines of their own.</param>
    /// <returns>The sentences of the walkthrough, in order: one that names several positions counts once for each.</returns>
    public ImmutableArray<GuideStep> StepsOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var folded = GuidePage.Fold(text);

        // The header repeats where the quest starts, and what comes under the walkthrough is the site's.
        var start = Math.Max(0, folded.IndexOf("mis en ligne", StringComparison.Ordinal));
        var end = folded.IndexOf("signaler un probleme", start, StringComparison.Ordinal);
        var steps = ImmutableArray.CreateBuilder<GuideStep>();
        (int, int)? at = null;

        foreach (var sentence in Sentence().Split(end < 0 ? text[start..] : text[start..end]))
        {
            var words = WordsOf(GuidePage.Position().Replace(sentence, " "));

            if (words.Length < 2)
                continue;

            var npcs = NamedIn(words, _npcs.Value, false).SelectMany(name => name.Ids).ToFrozenSet();
            var monsters = NamedIn(words, _monsters.Value, true).SelectMany(name => name.Ids).ToFrozenSet();
            var replies = Quote().Matches(sentence).Select(quote => string.Join(' ', WordsOf(quote.Groups[1].Value))).Where(quote => quote.Length > 0).ToFrozenSet(StringComparer.Ordinal);
            var step = new GuideStep(at, Significant(words), npcs, monsters, replies, words.Any(_fights.Contains));
            var positions = GuidePage.PositionsIn(sentence);

            foreach (var position in positions)
                steps.Add(step with { At = at = position });

            if (positions.Count is 0)
                steps.Add(step);
        }

        return steps.ToImmutable();
    }

    /// <summary>Tells what an objective's words and its quest's guide say of it.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objectiveId">One of its objectives.</param>
    /// <param name="page">The quest's page; null without one.</param>
    /// <param name="positionOf">Where a map is on the world map; null when nowhere.</param>
    /// <returns>The lead.</returns>
    public QuestLead LeadOf(in Quest quest, int objectiveId, GuidePage? page, Func<long, (int X, int Y)?> positionOf)
    {
        ArgumentNullException.ThrowIfNull(positionOf);

        var objectives = _tables.Quests.ObjectivesOf(quest).ToArray();
        var index = Math.Max(0, Array.FindIndex(objectives, objective => objective.Id == objectiveId));
        var objective = objectives[index];
        var words = WordsOf(TextOf(objective));
        var fight = Array.FindIndex(words, _fights.Contains);
        var prey = fight < 0 || objective.Kind is not QuestObjectiveKind.Free ? [] : NamedIn(words[fight..], _monsters.Value, true).Select(name => name.Ids).FirstOrDefault() ?? [];
        var named = objective.Kind is QuestObjectiveKind.Free ? NamedIn(words, _npcs.Value, false).SelectMany(name => name.Ids) : [];
        var items = objective.Kind is QuestObjectiveKind.Free ? NamedIn(words, _items.Value, false).SelectMany(name => name.Ids) : [];
        var (own, others) = page is null ? ([], []) : StepsFor(objectives, index, page.Steps, positionOf);

        return new QuestLead(
            fight >= 0 || objective.IsFight,
            [.. prey],
            [.. items.Distinct()],
            [.. named.Concat(own.SelectMany(step => step.Npcs)).Distinct()],
            [.. own.Where(step => step.IsFight).SelectMany(step => step.Monsters).Distinct()],
            own.SelectMany(step => step.Replies).ToFrozenSet(StringComparer.Ordinal),
            PlacesOf(own),
            [.. PlacesOf(others).Except(PlacesOf(own))]);
    }

    private static ImmutableArray<(int X, int Y)> PlacesOf(List<GuideStep> steps)
    {
        return [.. steps.Select(step => step.At).OfType<(int, int)>().Distinct()];
    }

    /// <summary>Gets a reply's words, as <see cref="QuestLead.Replies"/> has the guide's.</summary>
    /// <param name="replyId">The reply.</param>
    /// <returns>Its words joined; empty for one the pack has no text of.</returns>
    public string ReplyOf(int replyId)
    {
        return _tables.Npcs.TryGetReply(replyId, out var reply) && _texts.TryGet(Language, reply.TextId, out var text) ? string.Join(' ', WordsOf(text)) : "";
    }

    private static FrozenSet<string> Significant(IEnumerable<string> words)
    {
        return words.Where(word => word.Length >= ShortestWord && !_common.Contains(word)).ToFrozenSet(StringComparer.Ordinal);
    }

    // Those of the objective, the likeliest first, then the rest of the page: what comes after, then what is behind.
    private (List<GuideStep> Own, List<GuideStep> Others) StepsFor(QuestObjective[] objectives, int index, ImmutableArray<GuideStep> steps, Func<long, (int X, int Y)?> positionOf)
    {
        if (steps.IsEmpty)
            return ([], []);

        var shared = steps.SelectMany(step => step.Words).CountBy(word => word, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
        var scores = Array.ConvertAll(objectives, objective => Array.ConvertAll([.. steps], step => ScoreOf(objective, step)));
        var aligned = Align(scores, steps.Length);
        var before = aligned.Take(index).Where(step => step >= 0).DefaultIfEmpty(0).Max();
        var next = aligned.Skip(index + 1).FirstOrDefault(step => step > Math.Max(before, aligned[index]), steps.Length);
        var first = aligned[index] >= 0 ? aligned[index] : before;
        var own = steps.Skip(first).Take(Math.Max(1, next - first)).ToList();

        return (own, [.. steps.Skip(before).Take(first - before).Reverse(), .. steps.Skip(Math.Max(next, first + 1)), .. steps.Take(before).Reverse()]);

        double ScoreOf(QuestObjective objective, GuideStep step)
        {
            var score = Significant(WordsOf(TextOf(objective))).Where(step.Words.Contains).Sum(word => Math.Log((1.0 + steps.Length) / shared[word]));

            if (objective.IsTalk && step.Npcs.Contains(objective.Target))
                score += Named;

            if (objective.IsFight && step.IsFight && step.Monsters.Contains(objective.Target))
                score += Named;

            if (objective.MapId > 0 && step.At is { } at && positionOf(objective.MapId) == at)
                score += Named;

            return score;
        }
    }

    private string TextOf(in QuestObjective objective)
    {
        var nameId = objective.IsTalk ? _tables.Npcs.TryGetNpc(objective.Target, out var npc) ? npc.NameId : 0
            : objective.IsFight ? _tables.Monsters.TryGetMonster(objective.Target, out var monster) ? monster.NameId : 0
            : objective.Kind is QuestObjectiveKind.Free or QuestObjectiveKind.DiscoverMap ? objective.Target : 0;
        var item = objective.TakesItems && _tables.Items.TryGetItem(objective.Detail, out var asked) ? asked.NameId : 0;

        return $"{NameOf(nameId)} {NameOf(item)}";
    }

    private string NameOf(int nameId)
    {
        return nameId > 0 && _texts.TryGet(Language, nameId, out var name) ? name : "";
    }

    private FrozenDictionary<string, Name[]> Index(IEnumerable<(int Id, int NameId)> named)
    {
        return named.Select(thing => new Name(WordsOf(NameOf(thing.NameId)), thing.Id))
            .Where(name => name.Words.Sum(word => word.Length) >= ShortestName)
            .GroupBy(name => name.Words[0], StringComparer.Ordinal)
            .ToFrozenDictionary(sharing => sharing.Key, sharing => sharing.ToArray(), StringComparer.Ordinal);
    }

    [GeneratedRegex("[a-z0-9]+", RegexOptions.None, 1_000)]
    private static partial Regex Word();

    [GeneratedRegex(@"\n|(?<=[.!?…])\s+(?=[\p{Lu}«])", RegexOptions.None, 1_000)]
    private static partial Regex Sentence();

    [GeneratedRegex(@"«\s*([^»]{2,160}?)\s*»", RegexOptions.None, 1_000)]
    private static partial Regex Quote();

    /// <summary>A name by its words, and what bears it.</summary>
    private readonly record struct Name(string[] Words, int Id);
}
