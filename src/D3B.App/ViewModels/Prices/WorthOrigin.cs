namespace D3B.App.ViewModels.Prices;

/// <summary>Where the prices a session's loot is reckoned with come from (D737).</summary>
internal enum WorthOrigin
{
    /// <summary>Those of the session's end, kept with it.</summary>
    Kept,

    /// <summary>The averages of its day, found again after.</summary>
    Rebuilt,

    /// <summary>Today's on its server: it was kept without any.</summary>
    Today,

    /// <summary>Today's of the server that shows: which one it was played on is not known.</summary>
    UnknownServer,
}
