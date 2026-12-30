namespace D3B.App.ViewModels.Statistics;

/// <summary>A profile among those played over the period, the one that brings the most an hour first (D687).</summary>
/// <param name="Name">Its name, or its activity's.</param>
/// <param name="Rate">Its kamas an hour, said.</param>
/// <param name="Detail">Its sessions, its time and its fights.</param>
/// <param name="Share">Its kamas an hour, as a share of the best one's, from 0 to 100.</param>
internal sealed record StatisticsProfileViewModel(string Name, string Rate, string Detail, double Share);
