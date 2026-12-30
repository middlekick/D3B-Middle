namespace D3B.App.ViewModels.Statistics;

/// <summary>A day of the statistics' chart: what its sessions brought (D687).</summary>
/// <param name="Label">The day, short.</param>
/// <param name="Height">Its bar's height, in pixels.</param>
/// <param name="Tip">The day, its kamas and its time.</param>
internal sealed record StatisticsDayViewModel(string Label, double Height, string Tip);
