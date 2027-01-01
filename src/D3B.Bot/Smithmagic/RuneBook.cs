using System.Collections.Frozen;
using System.Collections.Immutable;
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

    // What a point of weight gives at 100 %, a level: the only formula published, a player's, which no measure confirms yet
    // (D690). The order of the items does not depend on it.
    private const double CrushRate = 0.01;

    // A focus gives the line it is on in full, and half of the others; an item no recipe makes gives half (Ankama's notes of 2015).
    private const double FocusShare = 0.5;
    private const double NoRecipeShare = 0.5;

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

    /// <summary>Gets the line an item would have of an effect it never has, for a goal to be set on (D814).</summary>
    /// <param name="effectId">The effect.</param>
    /// <returns>The line, at 0, or <see langword="null"/> for an effect no rune gives.</returns>
    public JetLine? ExoticOf(int effectId)
    {
        return _runes.ContainsKey(effectId) && _tables.Effects.TryGetEffect(effectId, out var effect) ? Line(effect, 0, 0, 0) : null;
    }

    /// <summary>Gets the effects runes give.</summary>
    /// <returns>Each with its smallest rune, the heaviest point first.</returns>
    public IReadOnlyList<Rune> Smallest()
    {
        return [.. _runes.Values.Select(runes => runes[^1]).OrderByDescending(rune => rune.Weight / rune.Points)];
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
    /// The lines put first before the others (D814); then the heaviest, as they take the most from the other lines when they
    /// fail; then the line furthest from its goal. A rune never goes above the goal, so a line misses at most what its smallest
    /// rune adds.
    /// </remarks>
    /// <param name="lines">The item's lines.</param>
    /// <param name="goals">The value each effect goes to; one without is left as it is.</param>
    /// <param name="first">The effects put first.</param>
    /// <returns>The runes, each with how many to put.</returns>
    public IReadOnlyList<(Rune Rune, int Count)> PlanOf(IReadOnlyList<JetLine> lines, IReadOnlyDictionary<int, int> goals, IReadOnlySet<int> first)
    {
        ArgumentNullException.ThrowIfNull(goals);
        ArgumentNullException.ThrowIfNull(first);

        var plan = new List<(Rune Rune, int Count, double Fill)>();

        foreach (var line in lines)
        {
            if (line.IsPenalty || !goals.TryGetValue(line.EffectId, out var goal) || !_runes.TryGetValue(line.EffectId, out var runes))
                continue;

            var missing = goal - line.Value;

            foreach (var rune in runes)
            {
                if (missing < rune.Points)
                    continue;

                plan.Add((rune, missing / rune.Points, (double)line.Value / goal));
                missing %= rune.Points;
            }
        }

        return [.. plan.OrderByDescending(step => first.Contains(step.Rune.EffectId)).ThenByDescending(step => step.Rune.Weight).ThenBy(step => step.Fill).Select(step => (step.Rune, step.Count))];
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

    /// <summary>Reckons what crushing an item gives at a coefficient of 100 %, at its average roll.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <param name="prices">The average prices, by item id.</param>
    /// <returns>What it gives, on the focus that sells for the most, or <see langword="null"/> when none of its runes has a price.</returns>
    public CrushEstimate? CrushOf(int itemId, IReadOnlyDictionary<int, long> prices)
    {
        if (JobOf(itemId) is null || !_tables.Items.TryGetItem(itemId, out var item))
            return null;

        // Crushing gives the smallest runes.
        var lines = new List<(Rune Rune, double Weight, long Price)>();

        foreach (var line in _tables.ItemLines.LinesOf(itemId))
        {
            if (line.Min > 0 && _runes.TryGetValue(line.EffectId, out var runes) && runes[^1] is { Weight: > 0 } rune)
                lines.Add((rune, (line.Min + Math.Max(line.Min, line.Max)) / 2.0 * PointWeight(line.EffectId), prices.GetValueOrDefault(rune.ItemId)));
        }

        if (!lines.Exists(line => line.Price > 0))
            return null;

        var rate = RateOf(item);
        var total = lines.Sum(line => line.Weight);

        CrushRune Given((Rune Rune, double Weight, long Price) line, double weight)
        {
            var count = weight * rate / line.Rune.Weight;

            return new CrushRune(line.Rune, count, count * line.Price);
        }

        var whole = lines.Select(line => Given(line, line.Weight)).OrderByDescending(rune => rune.Worth).ToImmutableArray();
        var focused = lines.Select(line => Given(line, line.Weight + ((total - line.Weight) * FocusShare))).MaxBy(rune => rune.Worth);
        var worth = whole.Sum(rune => rune.Worth);

        return focused.Worth > worth ? new CrushEstimate(focused.Rune.EffectId, [focused], focused.Worth) : new CrushEstimate(null, whole, worth);
    }

    /// <summary>Weighs the runes a crush gave against what the item's own lines would give at a coefficient of 100 %.</summary>
    /// <param name="itemId">The item crushed.</param>
    /// <param name="lines">Its lines, by effect.</param>
    /// <param name="count">How many of it.</param>
    /// <param name="runes">The runes given, by item.</param>
    /// <returns>The share, near 1 at 100 %; 0 when either weighs nothing.</returns>
    public double ShareOf(int itemId, IReadOnlyDictionary<int, int> lines, int count, IReadOnlyDictionary<int, int> runes)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(runes);

        if (!_tables.Items.TryGetItem(itemId, out var item))
            return 0;

        var whole = count * RateOf(item) * lines.Where(line => line.Value > 0 && _runes.ContainsKey(line.Key)).Sum(line => line.Value * PointWeight(line.Key));
        var given = _runes.Values.SelectMany(known => known).DistinctBy(rune => rune.ItemId).Sum(rune => rune.Weight * runes.GetValueOrDefault(rune.ItemId));

        return whole > 0 ? given / whole : 0;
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

    private double RateOf(Item item)
    {
        return item.Level * CrushRate * (_tables.Recipes.LinesOf(item.Id).Length > 0 ? 1 : NoRecipeShare);
    }

    private double PointWeight(int effectId)
    {
        return _tables.Effects.TryGetEffect(effectId, out var effect) ? Rate(effect) : 0;
    }
}
