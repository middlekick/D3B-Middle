using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Data;
using D3B.Data.Effects;
using D3B.Data.Items;

namespace D3B.Bot.Smithmagic;

/// <summary>What smithmagic is reckoned with: the weight of an equipment's lines, and the runes to put on it (D670).</summary>
/// <remarks>The odds of a rune are the server's, and the client does not hold them: the counts here are those of runes that all pass.</remarks>
public sealed class RuneBook
{
    // An item with it takes no rune any more: "Transcendé" (client 3.8.4.9).
    private const int Transcended = 2_825;

    private readonly GameTables _tables;
    private readonly FrozenDictionary<int, Rune[]> _runes;

    /// <summary>Initializes a new instance of the <see cref="RuneBook"/> class.</summary>
    /// <param name="tables">The client's tables.</param>
    public RuneBook(GameTables tables)
    {
        _tables = tables;
        _runes = tables.Items.Items.ToArray()
            .Where(item => item.TypeId is ItemType.SmithmagicRune)
            .SelectMany(item => tables.ItemLines.LinesOf(item.Id).ToArray())
            .Where(line => line.Min > 0)
            .Select(line => new Rune(line.ItemId, line.EffectId, line.Min, line.Min * PointWeight(line.EffectId)))
            .GroupBy(rune => rune.EffectId)
            .ToFrozenDictionary(group => group.Key, group => group.OrderByDescending(rune => rune.Points).ToArray());
    }

    /// <summary>Gets the job that works an item with runes.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <returns>The job's id, or <see langword="null"/> for an item no job does.</returns>
    public int? JobOf(int itemId)
    {
        return _tables.Items.TryGetItem(itemId, out var item) && _tables.Items.TryGetType(item.TypeId, out var type) && type.SmithmagicJobId is not 0 ? type.SmithmagicJobId : null;
    }

    /// <summary>Says whether an item still takes runes.</summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether it does.</returns>
    public bool Takes(InventoryItem item)
    {
        return !item.Effects.ContainsKey(Transcended) && JobOf(item.ItemId) is not null;
    }

    /// <summary>Reads the lines of an item: those it is rolled with, in the client's order, then those put there by a rune.</summary>
    /// <param name="item">The item.</param>
    /// <returns>Its lines.</returns>
    public IReadOnlyList<JetLine> LinesOf(InventoryItem item)
    {
        var lines = new List<JetLine>();

        foreach (var line in _tables.ItemLines.LinesOf(item.ItemId))
        {
            if (_tables.Effects.TryGetEffect(line.EffectId, out var effect) && lines.TrueForAll(known => known.EffectId != line.EffectId))
                lines.Add(Line(effect, item.Effects.GetValueOrDefault(line.EffectId), line.Min, line.Max));
        }

        foreach (var (id, value) in item.Effects)
        {
            if (_runes.ContainsKey(id) && _tables.Effects.TryGetEffect(id, out var effect) && lines.TrueForAll(known => known.EffectId != id))
                lines.Add(Line(effect, value, 0, 0));
        }

        return lines;
    }

    /// <summary>Reckons how good an item's lines are, by weight: 1 for each at its most, or above.</summary>
    /// <param name="lines">The item's lines.</param>
    /// <returns>The share, 0 for an item with no line to better.</returns>
    public static double QualityOf(IReadOnlyList<JetLine> lines)
    {
        var natural = lines.Where(line => !line.IsPenalty && !line.IsExotic).ToList();
        var most = natural.Sum(line => line.Max * line.PointWeight);

        return most > 0 ? natural.Sum(line => Math.Min(line.Value, line.Max) * line.PointWeight) / most : 0;
    }

    /// <summary>Lists the runes that take an item to its goal if each passes, in the order to put them.</summary>
    /// <remarks>
    /// The heaviest first, as they take the most from the other lines when they fail; then the line furthest from its goal. A
    /// rune never goes above the goal, so a line misses at most what its smallest rune adds.
    /// </remarks>
    /// <param name="lines">The item's lines.</param>
    /// <param name="percent">How far each line goes, from its least to its most, in percent.</param>
    /// <param name="left">The effects left as they are.</param>
    /// <returns>The runes, each with how many to put.</returns>
    public IReadOnlyList<(Rune Rune, int Count)> PlanOf(IReadOnlyList<JetLine> lines, int percent, IReadOnlySet<int> left)
    {
        var plan = new List<(Rune Rune, int Count, double Fill)>();

        foreach (var line in lines)
        {
            if (line.IsPenalty || line.IsExotic || left.Contains(line.EffectId) || !_runes.TryGetValue(line.EffectId, out var runes))
                continue;

            var goal = line.Goal(percent);
            var missing = goal - line.Value;

            foreach (var rune in runes)
            {
                if (missing < rune.Points)
                    continue;

                plan.Add((rune, missing / rune.Points, (double)line.Value / goal));
                missing %= rune.Points;
            }
        }

        return [.. plan.OrderByDescending(step => step.Rune.Weight).ThenBy(step => step.Fill).Select(step => (step.Rune, step.Count))];
    }

    /// <summary>Finds the rune to learn a job with on an item: the most weight a kama, on a line that has room for it.</summary>
    /// <remarks>The experience grows with the rune's weight, how much is the server's.</remarks>
    /// <param name="lines">The item's lines.</param>
    /// <param name="prices">The average prices, by item id.</param>
    /// <returns>The rune, or <see langword="null"/> when no line has room for one with a price.</returns>
    public Rune? TrainingOf(IReadOnlyList<JetLine> lines, IReadOnlyDictionary<int, long> prices)
    {
        return lines
            .Where(line => !line.IsPenalty && !line.IsExotic)
            .SelectMany(line => _runes.GetValueOrDefault(line.EffectId, []).Where(rune => line.Value + rune.Points <= line.Max))
            .Where(rune => prices.GetValueOrDefault(rune.ItemId) > 0)
            .OrderByDescending(rune => rune.Weight / prices.GetValueOrDefault(rune.ItemId))
            .Select(rune => (Rune?)rune)
            .FirstOrDefault();
    }

    private static JetLine Line(Effect effect, int value, int min, int max)
    {
        return new JetLine(effect.Id, effect.Characteristic, value, min, max, Rate(effect));
    }

    // As the client writes it: 0.2 a point of vitality, not the float's 0.20000000298.
    private static double Rate(Effect effect)
    {
        return Math.Round(effect.PowerRate, 3);
    }

    private double PointWeight(int effectId)
    {
        return _tables.Effects.TryGetEffect(effectId, out var effect) ? Rate(effect) : 0;
    }
}
