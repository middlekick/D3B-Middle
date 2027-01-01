namespace D3B.App.ViewModels.Prices;

/// <summary>What the player wants of a place (D782).</summary>
internal enum ZonePriority
{
    /// <summary>The kamas an hour, costs deducted.</summary>
    Kamas,

    /// <summary>The character's experience an hour.</summary>
    Experience,

    /// <summary>What is written in the search, an hour.</summary>
    Resource,

    /// <summary>The jobs' experience an hour.</summary>
    Job,

    /// <summary>The monsters' achievements left to finish there.</summary>
    Achievements,

    /// <summary>The archmonsters that live there.</summary>
    Archmonsters,
}
