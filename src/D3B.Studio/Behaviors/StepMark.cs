namespace D3B.Studio.Behaviors;

/// <summary>When a step of a list began and ended (D795).</summary>
/// <param name="Began">When it began, if it did.</param>
/// <param name="Ended">When it ended, if it did.</param>
/// <param name="End">How.</param>
public sealed record StepMark(DateTimeOffset? Began, DateTimeOffset? Ended, StepEnd End);
