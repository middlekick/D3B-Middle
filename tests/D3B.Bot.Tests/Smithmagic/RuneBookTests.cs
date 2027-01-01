using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>What the runes are reckoned with (D670), on an amulet of 41 to 60 of vitality, an action point and a penalty.</summary>
public sealed class RuneBookTests : IAsyncDisposable
{
    private static readonly HashSet<int> _none = [];

    private static readonly HashSet<int> _action = [TestPlay.ActionPointEffect];

    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();
    private readonly RuneBook _runes;

    public RuneBookTests()
    {
        _runes = new RuneBook(_play.Tables);
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
    }

    private static InventoryItem Amulet(params (int Effect, int Value)[] effects)
    {
        return new InventoryItem(1, TestPlay.Amulet, 1, InventoryItem.NotWorn) { Effects = effects.ToImmutableSortedDictionary(pair => pair.Effect, pair => pair.Value) };
    }

    private static Dictionary<int, int> Goals(int vitality, int action)
    {
        return new Dictionary<int, int> { [TestPlay.VitalityEffect] = vitality, [TestPlay.ActionPointEffect] = action };
    }

    [Fact]
    public void TheLinesAreWeighedAndAPenaltyWeighsNothing()
    {
        var lines = _runes.LinesOf(Amulet((TestPlay.VitalityEffect, 45), (TestPlay.PenaltyEffect, 7)));

        Assert.Equal([TestPlay.VitalityEffect, TestPlay.ActionPointEffect, TestPlay.PenaltyEffect], lines.Select(line => line.EffectId));
        Assert.Equal([9, 0, 0], lines.Select(line => line.Weight));

        // 9 of the 12 of vitality and the 100 of the action point.
        Assert.Equal(9 / 112.0, RuneBook.QualityOf(lines), 6);
    }

    [Fact]
    public void TheHeaviestRuneComesFirstAndNoRuneGoesAboveTheGoal()
    {
        var lines = _runes.LinesOf(Amulet((TestPlay.PenaltyEffect, 7)));

        // 60 of vitality: 50, then twice 5.
        Assert.Equal([(TestPlay.ActionPointRune, 1), (TestPlay.GreatVitalityRune, 1), (TestPlay.VitalityRune, 2)], _runes.PlanOf(lines, Goals(60, 1), _none).Select(step => (step.Rune.ItemId, step.Count)));

        // Half way from 41 to 60 is 51.
        Assert.Equal([(TestPlay.GreatVitalityRune, 1)], _runes.PlanOf(lines, new Dictionary<int, int> { [TestPlay.VitalityEffect] = lines[0].Goal(50) }, _none).Select(step => (step.Rune.ItemId, step.Count)));
    }

    [Fact]
    public void TheLinesPreferredComeFirstAndOnlyAGoalPushesALineOverOrAddsOne()
    {
        // A line above its most, and another the item does not have: both are asked for, never assumed.
        var lines = _runes.LinesOf(Amulet((TestPlay.VitalityEffect, 60)));
        var bare = _runes.ExoticOf(TestPlay.ActionPointEffect)!;

        Assert.Equal([(TestPlay.ActionPointRune, 1), (TestPlay.VitalityRune, 1)], _runes.PlanOf(lines, Goals(65, 1), _none).Select(step => (step.Rune.ItemId, step.Count)));
        Assert.Equal([(TestPlay.VitalityRune, 1), (TestPlay.ActionPointRune, 1)], _runes.PlanOf(lines, Goals(65, 1), new HashSet<int> { TestPlay.VitalityEffect }).Select(step => (step.Rune.ItemId, step.Count)));
        Assert.True(bare.IsExotic);
        Assert.Equal(TestPlay.ActionPointRune, Assert.Single(_runes.PlanOf([bare], Goals(0, 1), _action)).Rune.ItemId);
        Assert.Null(_runes.ExoticOf(TestPlay.PenaltyEffect));
        Assert.Equal([TestPlay.ActionPointRune, TestPlay.VitalityRune], _runes.Smallest().Select(rune => rune.ItemId));
    }

    [Fact]
    public void AnItemAtItsGoalOrTranscendedTakesNoMore()
    {
        var best = Amulet((TestPlay.VitalityEffect, 58), (TestPlay.ActionPointEffect, 1));

        // 2 of vitality are missing, less than the smallest rune.
        Assert.Empty(_runes.PlanOf(_runes.LinesOf(best), Goals(60, 1), _none));
        Assert.True(_runes.Takes(best));
        Assert.False(_runes.Takes(best with { Effects = best.Effects.Add(2_825, 1) }));
        Assert.False(_runes.Takes(new InventoryItem(1, TestPlay.Bread, 1, InventoryItem.NotWorn)));
    }

    [Fact]
    public void TheRuneToLearnWithGivesTheMostWeightAKamaWhereThereIsRoom()
    {
        var prices = new Dictionary<int, long> { [TestPlay.VitalityRune] = 10, [TestPlay.GreatVitalityRune] = 20, [TestPlay.ActionPointRune] = 100_000 };

        Assert.Equal(TestPlay.GreatVitalityRune, _runes.TrainingOf(_runes.LinesOf(Amulet()), prices)?.ItemId);
        Assert.Equal(TestPlay.VitalityRune, _runes.TrainingOf(_runes.LinesOf(Amulet((TestPlay.VitalityEffect, 45))), prices)?.ItemId);
        Assert.Null(_runes.TrainingOf(_runes.LinesOf(Amulet((TestPlay.VitalityEffect, 60), (TestPlay.ActionPointEffect, 1))), prices));
    }

    [Fact]
    public void CrushingFocusesOnTheLineThatSellsForTheMost()
    {
        var prices = new Dictionary<int, long> { [TestPlay.VitalityRune] = 10, [TestPlay.ActionPointRune] = 9_000 };

        // Level 1: a hundredth of the weight. The action point's 100, and half of the 10.1 of vitality.
        var estimate = _runes.CrushOf(TestPlay.Amulet, prices)!;

        Assert.Equal(TestPlay.ActionPointEffect, estimate.Focus);
        Assert.Equal((TestPlay.ActionPointRune, 0.010505), (Assert.Single(estimate.Runes).Rune.ItemId, Math.Round(estimate.Runes[0].Count, 6)));
        Assert.Equal(94.545, estimate.Worth, 6);
        Assert.Equal(200, estimate.BreakEven(189), 0);

        // Vitality alone sells: its own weight and half of the action point's, 60.1 in runes of 1.
        Assert.Equal(0.601, _runes.CrushOf(TestPlay.Amulet, new Dictionary<int, long> { [TestPlay.VitalityRune] = 10 })!.Runes[0].Count, 6);
        Assert.Null(_runes.CrushOf(TestPlay.Amulet, new Dictionary<int, long>()));
        Assert.Null(_runes.CrushOf(TestPlay.Bread, prices));
    }
}
