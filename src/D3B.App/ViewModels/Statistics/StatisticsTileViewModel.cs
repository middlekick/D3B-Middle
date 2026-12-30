namespace D3B.App.ViewModels.Statistics;

/// <summary>A figure at the top of the statistics (D687).</summary>
/// <param name="Name">What it counts.</param>
/// <param name="Value">The figure, said.</param>
/// <param name="Detail">What it is made of.</param>
internal sealed record StatisticsTileViewModel(string Name, string Value, string Detail);
