namespace D3B.Bot.Activities;

/// <summary>What a step of a list does to the run once it failed (D794).</summary>
public enum StepFailure
{
    /// <summary>It is tried again, then given up for the next one after the same failure a few times.</summary>
    Retry = 0,

    /// <summary>It is given up at once for the next one.</summary>
    Skip = 1,

    /// <summary>The run ends there.</summary>
    Stop = 2,
}
