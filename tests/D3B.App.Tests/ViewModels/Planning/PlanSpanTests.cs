using D3B.App.ViewModels.Planning;
using D3B.Studio.Behaviors;

namespace D3B.App.Tests.ViewModels.Planning;

public sealed class PlanSpanTests
{
    private static readonly DateTimeOffset _now = new(2027, 1, 1, 22, 0, 0, TimeSpan.Zero);

    private static readonly PlanStep[] _steps = [new(TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(60)), new(TimeSpan.FromMinutes(90), TimeSpan.FromMinutes(120)), new(TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(20))];

    private static DateTimeOffset At(int minutes)
    {
        return _now.AddMinutes(minutes);
    }

    [Fact]
    public void StepsNeverPlayedFollowOneAnotherFromNow()
    {
        var spans = PlanSpan.Of(_steps, null, false, _now);

        Assert.Equal([(At(0), At(30), At(60)), (At(30), At(120), At(180)), (At(120), At(140), At(200))], spans.Select(span => (span.From, span.To, span.Latest)));
    }

    [Fact]
    public void WhatWasPlayedStaysWhereItWasAndTheRestFollowsTheStepPlaying()
    {
        var place = new PlanProgress(At(-60), [new(At(-60), At(-25), StepEnd.Done), new(At(-25), null, StepEnd.None), new(null, null, StepEnd.None)], false);
        var spans = PlanSpan.Of(_steps, place, true, _now);

        Assert.Equal((At(-60), At(-25), StepEnd.Done), (spans[0].From, spans[0].To, spans[0].End));
        Assert.Equal((At(-25), At(65), At(95), true), (spans[1].From, spans[1].To, spans[1].Latest, spans[1].IsPlaying));
        Assert.Equal((At(65), At(85), At(115)), (spans[2].From, spans[2].To, spans[2].Latest));

        // Longer than it ever was: it ends now at the soonest, never before.
        Assert.Equal(At(200), PlanSpan.Of(_steps, place, true, At(200))[1].To);

        // Cut: the step is to be played anew, from now.
        Assert.Equal((At(0), At(90), false), (PlanSpan.Of(_steps, place, false, _now)[1].From, PlanSpan.Of(_steps, place, false, _now)[1].To, PlanSpan.Of(_steps, place, false, _now)[1].IsPlaying));
    }

    [Fact]
    public void AListEditedSinceForgetsWhatWasNotedOfItsSteps()
    {
        var place = new PlanProgress(At(-60), [new(At(-60), At(-25), StepEnd.Done)], false);

        Assert.All(PlanSpan.Of(_steps, place, false, _now), span => Assert.Equal(StepEnd.None, span.End));
    }
}
