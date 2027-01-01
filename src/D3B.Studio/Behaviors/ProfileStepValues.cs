using D3B.Bot.Activities;

namespace D3B.Studio.Behaviors;

/// <summary>A profile of the project played as a step of a list (D792).</summary>
public sealed class ProfileStepValues
{
    /// <summary>The longest a step may be given, in minutes: a day.</summary>
    public const int MostMinutes = 1_440;

    /// <summary>Gets or sets the profile's id.</summary>
    public string Profile { get; set; } = "";

    /// <summary>Gets or sets how long it is played at most, in minutes: a condition that never holds does not hold the list for ever.</summary>
    public int Minutes { get; set; } = 120;

    /// <summary>Gets or sets what happens should it fail.</summary>
    public StepFailure OnFailure { get; set; }
}
