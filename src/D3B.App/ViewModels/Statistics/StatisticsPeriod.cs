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

    /// <summary>The day before today (D743).</summary>
    Yesterday,

    /// <summary>The last 30 days of the calendar, today among them (D743).</summary>
    Days30,

    /// <summary>The month of the calendar under way (D743).</summary>
    Month,

    /// <summary>From one day to another, both among them (D743).</summary>
    Chosen,
}
