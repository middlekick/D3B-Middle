using System.Windows.Input;
using D3B.App.Controls;

namespace D3B.App.ViewModels.Planning;

/// <summary>A step of a planning on the day's line (D795).</summary>
internal sealed class PlanStepViewModel
{
    /// <summary>Gets its number.</summary>
    public required string Number { get; init; }

    /// <summary>Gets what it plays.</summary>
    public required string Name { get; init; }

    /// <summary>Gets until when it is played, and what happens should it fail.</summary>
    public required string Detail { get; init; }

    /// <summary>Gets from when to when.</summary>
    public required string Hours { get; init; }

    /// <summary>Gets how long it lasts.</summary>
    public required string Length { get; init; }

    /// <summary>Gets where it stands.</summary>
    public required string State { get; init; }

    /// <summary>Gets that state's tone.</summary>
    public required Tone Tone { get; init; }

    /// <summary>Gets where its bar begins on the day's line, from 0 to 100.</summary>
    public double From { get; init; }

    /// <summary>Gets where its bar ends.</summary>
    public double To { get; init; }

    /// <summary>Gets what begins the planning at this step.</summary>
    public required ICommand BeginCommand { get; init; }

    /// <summary>Gets whether the planning can begin at it: a step that is not the first, while nothing plays.</summary>
    public bool CanBegin { get; init; }
}
