namespace D3B.App.ViewModels.Planning;

/// <summary>How long a step should last, and may (D795).</summary>
/// <param name="Expected">How long it should, from the sessions played.</param>
/// <param name="Most">How long it may.</param>
internal readonly record struct PlanStep(TimeSpan Expected, TimeSpan Most);
