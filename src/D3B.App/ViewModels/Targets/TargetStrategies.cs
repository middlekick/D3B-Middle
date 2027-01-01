namespace D3B.App.ViewModels.Targets;

/// <summary>What a way to a result is the best at (D826).</summary>
[Flags]
internal enum TargetStrategies
{
    /// <summary>Another way, shown to compare.</summary>
    None = 0,

    /// <summary>The least to pay.</summary>
    Cheapest = 1,

    /// <summary>The shortest.</summary>
    Fastest = 2,

    /// <summary>The least of both together.</summary>
    Balanced = 4,
}
