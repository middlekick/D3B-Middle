using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Prices;

public sealed class FarmEstimatorTests
{
    [Fact]
    public async Task ASubAreaIsWorthWhatItsMonstersDropAtTheAveragePricesOverTheTimeItsFightsTake()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var estimator = new FarmEstimator(play.World, play.Tables, play.Maps) { LeastMaps = 1 };
        var prices = new Dictionary<int, long> { [TestPlay.Ash] = 100 }.ToFrozenDictionary();
        var state = CharacterState.Chosen(TestPlay.Key, TestPlay.Chosen().Success.Character) with
        {
            Life = 100,
            MaxLife = 500,
            Spells = ImmutableSortedDictionary.CreateRange(new Dictionary<int, int> { [TestPlay.BlowSpellId] = 1 }),
            SubscriptionEnd = DateTimeOffset.MaxValue,
            Characteristics = ImmutableSortedDictionary.CreateRange(new Dictionary<int, int> { [1] = 6, [23] = 3 }),
        };

        var estimate = Assert.Single(estimator.Rank(state, prices, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken));

        // Four larvae, each dropping an ash one time in two, by a character of no prospecting; a fight of one turn.
        Assert.Equal((TestPlay.SubAreaId, 200.0, FarmEstimator.Turn + FarmEstimator.Between), (estimate.SubAreaId, estimate.PerFight, estimate.Fight));
        Assert.Equal(200 * 3_600 / 24.0, estimate.PerHour, 3);
        Assert.Equal((TestPlay.Ash, 200.0), Assert.Single(estimate.Best));

        // Where an item comes from, whatever the character: one time in two on average over the larva's two grades.
        Assert.Equal((TestPlay.LarvaId, TestPlay.SubAreaId, 50.0), estimator.BestDropOf(TestPlay.Ash));
        Assert.Null(estimator.BestDropOf(TestPlay.Bread));

        // Twice the prospecting would drop each of them for sure; what has no price is worth nothing, and an unknown character fights nobody.
        var lucky = state with { Characteristics = state.Characteristics.SetItem(48, 400) };

        Assert.Equal(400, Assert.Single(estimator.Rank(lucky, prices, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken)).PerFight);
        Assert.Empty(estimator.Rank(state, FrozenDictionary<int, long>.Empty, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken));
        Assert.Empty(estimator.Rank(state with { Characteristics = ImmutableSortedDictionary<int, int>.Empty }, prices, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken));
    }
}
