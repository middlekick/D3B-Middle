using System.Collections.Immutable;
using D3B.Bot.Breeding;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Mounts;

namespace D3B.Bot.Tests.Breeding;

/// <summary>What to do next in a breeding (D724).</summary>
public sealed class BreedingAdvisorTests : IAsyncDisposable
{
    private const int Full = MountCatalog.FullGauge;

    private static readonly DateTimeOffset _now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    private static readonly BreedingOptions _options = new() { Chance = 100 };

    private readonly TestPlay _play = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private IReadOnlyList<BreedingTask> Tasks(int itemId, Stable? stable)
    {
        Assert.True(_play.Tables.Mounts.TryGetMount(itemId, out var mount));

        var plan = new BreedingPlanner(_play.Tables).Plan(mount, 1, [.. stable?.Mounts.Values ?? []], new Dictionary<int, long>(), _options);

        return BreedingAdvisor.Tasks(plan, stable, _play.Tables.Mounts, _options);
    }

    private static Stable Of(PaddockGauge[] active, params OwnedMount[] mounts)
    {
        return Stable.Empty(0) with
        {
            At = _now,
            Mounts = mounts.ToImmutableDictionary(mount => mount.Id),
            Paddocks = ImmutableSortedDictionary<int, PaddockReading>.Empty.Add(1, new PaddockReading(_now, mounts.Count(mount => mount.Paddock is 1), [.. active])),
        };
    }

    [Fact]
    public void ReadyMountsOfThePairBreedWhicheverIsTheMale()
    {
        var tasks = Tasks(TestPlay.BredMount, Of([],
            BreedingPlannerTests.Owned("a", TestPlay.WildMount, isMale: false, grown: Full, love: Full),
            BreedingPlannerTests.Owned("b", TestPlay.OtherWildMount, isMale: true, grown: Full, love: Full)));

        var task = Assert.Single(tasks);

        Assert.Equal((BreedingTaskKind.Mate, "b", "a"), (task.Kind, task.Mounts[0].Id, task.Mounts[1].Id));
    }

    [Fact]
    public void TwoOfOneSexDoNotBreed()
    {
        var tasks = Tasks(TestPlay.BredMount, Of([], BreedingPlannerTests.Owned("a", TestPlay.WildMount, grown: Full, love: Full), BreedingPlannerTests.Owned("b", TestPlay.OtherWildMount, grown: Full, love: Full)));

        Assert.DoesNotContain(tasks, task => task.Kind is BreedingTaskKind.Mate);
    }

    [Theory]
    [InlineData(0, 0, 10, PaddockGauge.Slapper)]
    [InlineData(0, 0, -2_001, PaddockGauge.Patter)]
    [InlineData(0, 0, -1, PaddockGauge.Blaster)]
    [InlineData(Full, 0, -1, PaddockGauge.Patter)]
    [InlineData(Full, 0, 0, PaddockGauge.DragoButt)]
    public void ThePaddocksGaugesFollowTheMountsSerenity(int grown, int love, int serenity, PaddockGauge gauge)
    {
        var tasks = Tasks(TestPlay.BredMount, Of([], BreedingPlannerTests.Owned("a", TestPlay.WildMount, grown: grown, love: love, serenity: serenity, paddock: 1)));
        var task = Assert.Single(tasks, task => task.Kind is BreedingTaskKind.Set);

        Assert.Equal((1, gauge), (task.Paddock, task.Gauges![0]));
    }

    [Fact]
    public void AGaugeAlreadyActiveIsWaitedForUntilItsHour()
    {
        var tasks = Tasks(TestPlay.BredMount, Of([PaddockGauge.DragoButt], BreedingPlannerTests.Owned("a", TestPlay.WildMount, grown: Full, love: Full - 3_600, paddock: 1)));

        // 10 points each 10 seconds; what can be done now comes before.
        Assert.Equal((BreedingTaskKind.Wait, _now.AddHours(1)), (tasks[^1].Kind, tasks[^1].At));
        Assert.Equal((BreedingTaskKind.Capture, TestPlay.OtherWildMount, 1), (tasks[0].Kind, tasks[0].ItemId, tasks[0].Count));
    }

    [Fact]
    public void MountsThatBredAreClonedAndTheOthersGoToAPaddock()
    {
        var tasks = Tasks(TestPlay.BredMount, Of([],
            BreedingPlannerTests.Owned("a", TestPlay.WildMount, isSterile: true),
            BreedingPlannerTests.Owned("b", TestPlay.WildMount, isSterile: true),
            BreedingPlannerTests.Owned("c", TestPlay.OtherWildMount)));

        Assert.Equal([BreedingTaskKind.Clone, BreedingTaskKind.Place], tasks.Select(task => task.Kind));
    }

    [Fact]
    public void OnlyTheMountsTheMatingsAskForArePutTogetherByWhatTheyNeed()
    {
        // One birth is lacking: one couple is raised, the nearest to ready, whatever the stable holds.
        var tasks = Tasks(TestPlay.BredMount, Of([],
            BreedingPlannerTests.Owned("a", TestPlay.WildMount),
            BreedingPlannerTests.Owned("b", TestPlay.WildMount, grown: Full),
            BreedingPlannerTests.Owned("c", TestPlay.OtherWildMount),
            BreedingPlannerTests.Owned("d", TestPlay.OtherWildMount, isMale: false, serenity: -1),
            BreedingPlannerTests.Owned("e", TestPlay.OtherWildMount, isMale: false, serenity: -1)));

        Assert.All(tasks, task => Assert.Equal(BreedingTaskKind.Place, task.Kind));
        Assert.Equal([("d", PaddockGauge.Blaster), ("b", PaddockGauge.DragoButt)], tasks.Select(task => (Assert.Single(task.Mounts).Id, task.Gauges![0])));
    }

    [Fact]
    public void AMountThatIsAnItemGoesToTheStableFirst()
    {
        var tasks = Tasks(TestPlay.BredMount, Of([],
            BreedingPlannerTests.Owned("a", TestPlay.WildMount, isMale: false, grown: Full, love: Full, paddock: Stable.Bank),
            BreedingPlannerTests.Owned("b", TestPlay.OtherWildMount, grown: Full, love: Full, paddock: Stable.Bags)));

        Assert.Equal((BreedingTaskKind.Unpack, 2), (Assert.Single(tasks).Kind, tasks[0].Mounts.Count));
    }

    [Fact]
    public void WhatWasNeverReadIsOpenedFirstAndNothingIsLeftOnceItIsOwned()
    {
        Assert.Equal(BreedingTaskKind.Read, Tasks(TestPlay.BredMount, null)[0].Kind);

        var known = Of([]) with { Paddocks = ImmutableSortedDictionary<int, PaddockReading>.Empty.Add(2, new PaddockReading(null, 4, [])) };

        Assert.Equal((BreedingTaskKind.Read, 2), (Tasks(TestPlay.BredMount, known)[0].Kind, Tasks(TestPlay.BredMount, known)[0].Paddock));
        Assert.Empty(Tasks(TestPlay.BredMount, Of([], BreedingPlannerTests.Owned("a", TestPlay.BredMount))));
    }
}
