namespace D3B.App.ViewModels.Statistics;

/// <summary>What the charts follow day by day (D784).</summary>
internal enum GrowthKind
{
    /// <summary>The kamas, the goods and the lots on sale, as counted each day.</summary>
    Wealth,

    /// <summary>The kamas received.</summary>
    Received,

    /// <summary>The kamas spent.</summary>
    Spent,

    /// <summary>The characters' experience.</summary>
    Experience,

    /// <summary>The jobs' experience.</summary>
    Jobs,

    /// <summary>What the loot is worth, at the prices of its session.</summary>
    Loot,
}
