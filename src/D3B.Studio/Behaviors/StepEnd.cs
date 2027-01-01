namespace D3B.Studio.Behaviors;

/// <summary>How a step of a list ended (D795).</summary>
public enum StepEnd
{
    /// <summary>It has not ended.</summary>
    None = 0,

    /// <summary>It was played to its end, or until its condition.</summary>
    Done = 1,

    /// <summary>Its time was up.</summary>
    TimeUp = 2,

    /// <summary>It was given up after it failed.</summary>
    GivenUp = 3,

    /// <summary>It was played before the run was taken up again.</summary>
    Before = 4,
}
