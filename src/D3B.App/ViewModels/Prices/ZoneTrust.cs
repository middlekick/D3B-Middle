namespace D3B.App.ViewModels.Prices;

/// <summary>How far what a place brought can be believed (D780).</summary>
internal enum ZoneTrust
{
    /// <summary>Only reckoned: never played enough to say.</summary>
    Reckoned,

    /// <summary>Under two hours, or a single session: luck may have made it.</summary>
    Fragile,

    /// <summary>Two hours and two sessions at least.</summary>
    Fair,

    /// <summary>Five hours at least, over three sessions that brought about the same an hour.</summary>
    Reproduced,
}
