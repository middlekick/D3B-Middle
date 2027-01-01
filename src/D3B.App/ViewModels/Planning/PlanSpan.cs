using D3B.Studio.Behaviors;

namespace D3B.App.ViewModels.Planning;

/// <summary>Where a step of a planning stands on the day's line (D795).</summary>
/// <param name="From">When it began, or should.</param>
/// <param name="To">When it ended, or should.</param>
/// <param name="Latest">When it ends at the latest.</param>
/// <param name="End">How it ended, if it did.</param>
/// <param name="IsPlaying">Whether it is being played.</param>
internal sealed record PlanSpan(DateTimeOffset From, DateTimeOffset To, DateTimeOffset Latest, StepEnd End, bool IsPlaying)
{
    /// <summary>Places the steps one after another: what was played where it was, the rest from now.</summary>
    /// <param name="steps">How long each should last.</param>
    /// <param name="place">Where the character is in them, if it played them.</param>
    /// <param name="isPlaying">Whether it plays them now.</param>
    /// <param name="now">The time.</param>
    /// <returns>Each step's span, in order.</returns>
    public static IReadOnlyList<PlanSpan> Of(IReadOnlyList<PlanStep> steps, PlanProgress? place, bool isPlaying, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(steps);

        var spans = new List<PlanSpan>(steps.Count);
        var (soon, late) = (now, now);

        for (var index = 0; index < steps.Count; index++)
        {
            // A list edited since has other steps: what was noted of them says nothing of these.
            var mark = place?.Steps.Length == steps.Count ? place.Steps[index] : new StepMark(null, null, StepEnd.None);

            if (mark.End is not StepEnd.None)
            {
                var ended = mark.Ended ?? mark.Began ?? now;

                spans.Add(new PlanSpan(mark.Began ?? ended, ended, ended, mark.End, false));

                continue;
            }

            var began = isPlaying ? mark.Began : null;
            var from = began ?? soon;

            soon = Later(from + steps[index].Expected, began is null ? from : now);
            late = Later((began ?? late) + steps[index].Most, soon);
            spans.Add(new PlanSpan(from, soon, late, StepEnd.None, began is not null));
        }

        return spans;
    }

    private static DateTimeOffset Later(DateTimeOffset one, DateTimeOffset other)
    {
        return one > other ? one : other;
    }
}
