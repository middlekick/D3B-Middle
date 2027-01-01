namespace D3B.App.ViewModels.Home;

/// <summary>What a line of the day's list is about (D828), in the order they show.</summary>
internal enum DailyKind
{
    /// <summary>The Almanax's offering.</summary>
    Almanax,

    /// <summary>The wanted notices taken, or open to the character.</summary>
    Notices,

    /// <summary>The lots that end soon, or have waited long.</summary>
    Sales,

    /// <summary>The mounts ready to mate.</summary>
    Mounts,

    /// <summary>The results asked for and not had yet.</summary>
    Targets,
}
