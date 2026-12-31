namespace D3B.App.ViewModels.Statistics;

/// <summary>Which runs the statistics page counts, a run over its edge for the part within (D146, D738).</summary>
internal enum StatisticsPeriod
{
    /// <summary>Today, from midnight by the machine's clock.</summary>
    Today,

    /// <summary>The last 7 days of the calendar, today among them.</summary>
    Week,

    /// <summary>Every run kept.</summary>
    All,
}
