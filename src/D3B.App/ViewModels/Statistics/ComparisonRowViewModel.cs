namespace D3B.App.ViewModels.Statistics;

/// <summary>A line of two sessions put side by side (D783).</summary>
/// <param name="Name">What is compared.</param>
/// <param name="Left">The first session's.</param>
/// <param name="Right">The second's.</param>
internal sealed record ComparisonRowViewModel(string Name, string Left, string Right);
