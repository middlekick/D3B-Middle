using D3B.Bot.Activities;
using D3B.Bot.Runtime;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using static D3B.Studio.Tests.Behaviors.TestBehaviors;

namespace D3B.Studio.Tests.Behaviors;

/// <summary>Profiles played one after another by a list of steps: their time, their conditions, their failures, and the list taken up again (D792 to D795).</summary>
public sealed class PlanningTests : IAsyncDisposable
{
    private static readonly TimeSpan _second = TimeSpan.FromSeconds(5);

    private readonly TestBehaviors _behaviors = new();

    public ValueTask DisposeAsync()
    {
        return _behaviors.DisposeAsync();
    }

    private async Task<ProfileAsset> ProfileAsync(string name, GraphNode node)
    {
        var behavior = await _behaviors.Assets.SaveAsync(Behavior(new BehaviorState("main", "Main") { Actions = Chain(node) }) with { Name = name }, TestContext.Current.CancellationToken);

        return await _behaviors.Assets.SaveAsync(ProfileOf(behavior) with { Name = name }, TestContext.Current.CancellationToken);
    }

    private Task<ProfileAsset> NotingAsync(string name)
    {
        return ProfileAsync(name, Note("note", name));
    }

    private static NodeCall Play(string profile, int minutes = 60, StepFailure failure = StepFailure.Retry)
    {
        return new NodeCall(BehaviorSequences.PlayProfile, Values(("Profile", profile), ("Minutes", minutes), ("OnFailure", failure.ToString())));
    }

    private static BehaviorAsset Planning(params NodeCall[] steps)
    {
        return BehaviorSequences.Write(new BehaviorAsset { Id = AssetLibrary.NewId(), Name = "Night" }, new BehaviorSequence([.. steps], StepRepeat.Once));
    }

    private async Task<(BotActor Bot, ActivityRun Run, ActivityOutcome Outcome)> RunAsync(BehaviorAsset planning)
    {
        var (_, bot) = await _behaviors.Play.EnterAsync(300);
        var run = await _behaviors.StartAsync(bot, planning);

        await _behaviors.Play.AdvanceUntilAsync(() => run.IsOver, _second);

        return (bot, run, await run.Completion);
    }

    private StepEnd[] Ends(BotActor bot, BehaviorAsset planning)
    {
        return [.. PlanProgress.Of(_behaviors.Variables, bot.Key, planning.Id)!.Steps.Select(step => step.End)];
    }

    [Fact]
    public async Task TheProfilesArePlayedInOrderAndThePlaceOfEachIsKept()
    {
        var planning = Planning(Play((await NotingAsync("first")).Id), Play((await NotingAsync("second")).Id));
        var (bot, _, outcome) = await RunAsync(planning);

        Assert.Equal(ActivityOutcome.Done, outcome);
        Assert.Equal(["first", "second"], Notes(bot));
        Assert.Equal([StepEnd.Done, StepEnd.Done], Ends(bot, planning));
        Assert.True(PlanProgress.Of(_behaviors.Variables, bot.Key, planning.Id)!.IsOver);
    }

    [Fact]
    public async Task AConditionThatNeverHoldsEndsWithTheTimeOfItsStep()
    {
        var endless = await ProfileAsync("endless", Node("plain", PlainActivityId));
        var until = StepRepeat.Until(new NodeCall("fights.won", Values(("Count", 1))));
        var planning = Planning(Play(endless.Id, 5) with { Repeat = until }, Play((await NotingAsync("after")).Id));
        var (bot, _, outcome) = await RunAsync(planning);
        var step = PlanProgress.Of(_behaviors.Variables, bot.Key, planning.Id)!.Steps[0];

        Assert.Equal(ActivityOutcome.Done, outcome);
        Assert.Equal([StepEnd.TimeUp, StepEnd.Done], Ends(bot, planning));
        Assert.InRange(step.Ended!.Value - step.Began!.Value, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(7));
        Assert.Equal("after", Notes(bot)[^1]);
    }

    [Fact]
    public async Task AConditionOfTimeIsCountedFromTheStepNotFromTheRun()
    {
        var endless = await ProfileAsync("endless", Node("plain", PlainActivityId));
        var until = StepRepeat.Until(new NodeCall("run.longerThan", Values(("Minutes", 3))));
        var planning = Planning(Play(endless.Id) with { Repeat = until }, Play(endless.Id) with { Repeat = until });
        var (bot, _, _) = await RunAsync(planning);

        Assert.Equal([StepEnd.Done, StepEnd.Done], Ends(bot, planning));
        Assert.All(PlanProgress.Of(_behaviors.Variables, bot.Key, planning.Id)!.Steps, step => Assert.InRange(step.Ended!.Value - step.Began!.Value, TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public async Task AProfileThatEndsAtOnceIsNotPlayedAllNightForAConditionThatNeverHolds()
    {
        var until = StepRepeat.Until(new NodeCall("fights.won", Values(("Count", 1))));
        var planning = Planning(Play((await NotingAsync("short")).Id) with { Repeat = until }, Play((await NotingAsync("after")).Id));
        var (bot, _, outcome) = await RunAsync(planning);

        Assert.Equal(ActivityOutcome.Done, outcome);
        Assert.Equal(("short", "after", 3), (Notes(bot)[0], Notes(bot)[^1], Notes(bot).Count));
    }

    [Fact]
    public async Task AProfilePlayedThreeTimesIsPlayedThreeTimes()
    {
        var (bot, _, _) = await RunAsync(Planning(Play((await NotingAsync("run")).Id) with { Repeat = StepRepeat.Times(3) }));

        Assert.Equal(["run", "run", "run"], Notes(bot));
    }

    [Theory]
    [InlineData(StepFailure.Retry, 3)]
    [InlineData(StepFailure.Skip, 1)]
    public async Task AProfileThatFailsIsPassedAsItsStepSays(StepFailure failure, int played)
    {
        var broken = await ProfileAsync("broken", Node("broken", BrokenActivityId));
        var planning = Planning(Play(broken.Id, 60, failure), Play((await NotingAsync("after")).Id));
        var (bot, run, outcome) = await RunAsync(planning);

        Assert.Equal(ActivityOutcome.Done, outcome);
        Assert.Equal([StepEnd.GivenUp, StepEnd.Done], Ends(bot, planning));
        Assert.Equal(played, _behaviors.Activities.OfType<D3B.Bot.Tests.Activities.FailingActivity>().Sum(activity => activity.Started));
        Assert.Contains("after", Notes(bot));
        Assert.NotEmpty(run.Reasons);
    }

    [Fact]
    public async Task AFailureThatStopsEverythingLeavesTheStepToTakeUpAgain()
    {
        var broken = await ProfileAsync("broken", Node("broken", BrokenActivityId));
        var planning = Planning(Play((await NotingAsync("before")).Id), Play(broken.Id, 60, StepFailure.Stop), Play((await NotingAsync("after")).Id));
        var (bot, _, outcome) = await RunAsync(planning);

        Assert.Equal(ActivityOutcome.Failed, outcome);
        Assert.Equal(["before"], Notes(bot));

        var place = PlanProgress.Of(_behaviors.Variables, bot.Key, planning.Id)!;

        Assert.Equal(1, place.Next);

        // Taken up again at the step after, as its owner asks: what was played before is not played again.
        (place with { ResumeAt = 2 }).Keep(_behaviors.Variables, bot.Key, planning.Id);

        var again = _behaviors.Starter.Start(bot, ProfileOf(planning)).Run!;

        await _behaviors.Play.AdvanceUntilAsync(() => again.IsOver, _second);

        Assert.Equal(["before", "after"], Notes(bot));
        Assert.Equal([StepEnd.Done, StepEnd.Before, StepEnd.Done], Ends(bot, planning));

        // Started anew, it begins at its first step.
        Assert.Null(PlanProgress.Of(_behaviors.Variables, bot.Key, planning.Id)!.ResumeAt);
    }

    [Fact]
    public async Task AProfileGoneOrThatPlaysProfilesItselfIsPassedForTheNext()
    {
        var inner = await _behaviors.Assets.SaveAsync(Planning(Play((await NotingAsync("inner")).Id)) with { Name = "Inner night" }, TestContext.Current.CancellationToken);
        var nested = await _behaviors.Assets.SaveAsync(ProfileOf(inner) with { Name = "nested" }, TestContext.Current.CancellationToken);
        var planning = Planning(Play("gone"), Play(nested.Id), Play((await NotingAsync("after")).Id));
        var (bot, _, outcome) = await RunAsync(planning);

        Assert.Equal(ActivityOutcome.Done, outcome);
        Assert.Equal([StepEnd.GivenUp, StepEnd.GivenUp, StepEnd.Done], Ends(bot, planning));
        Assert.Equal(["after"], Notes(bot));
    }

    [Fact]
    public void APlanningUsesTheProfilesItPlays()
    {
        Assert.Equal(["a", "b"], Planning(Play("a"), Play("b"), Play("a")).Uses());
    }
}
