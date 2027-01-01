namespace D3B.App.ViewModels.Jobs;

/// <summary>What one use of the ingredients leaves (D788).</summary>
/// <param name="Name">The use.</param>
/// <param name="Result">The kamas it leaves, or that it is unknown.</param>
/// <param name="Detail">How that is counted.</param>
/// <param name="IsBest">Whether it leaves the most of those known.</param>
internal sealed record OutcomeViewModel(string Name, string Result, string Detail, bool IsBest);
