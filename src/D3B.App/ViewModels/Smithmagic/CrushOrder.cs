namespace D3B.App.ViewModels.Smithmagic;

/// <summary>How the items to crush are ranked (D690, D718).</summary>
internal enum CrushOrder
{
    /// <summary>Those that pay from the lowest coefficient first.</summary>
    Safest,

    /// <summary>Those that bring the most first, at their last known coefficient, else at 100 %.</summary>
    Richest,

    /// <summary>Those that bring the most for what they cost first (D818).</summary>
    Best,

    /// <summary>Only those whose coefficient is known, those that bring the most first.</summary>
    Known,
}
