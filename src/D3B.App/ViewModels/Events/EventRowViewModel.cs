using System.Windows.Input;
using D3B.App.Controls;

namespace D3B.App.ViewModels.Events;

/// <summary>Something that happened, as the notifications and the home page list it (D759).</summary>
internal sealed record EventRowViewModel
{
    /// <summary>Gets the event's id.</summary>
    public required int Id { get; init; }

    /// <summary>Gets what happened.</summary>
    public required string Title { get; init; }

    /// <summary>Gets who and what it played.</summary>
    public required string Who { get; init; }

    /// <summary>Gets when, the last time.</summary>
    public required string When { get; init; }

    /// <summary>Gets why, empty when nothing says it.</summary>
    public string Reason { get; init; } = "";

    /// <summary>Gets the event's sheet, a line for each thing it can say.</summary>
    public IReadOnlyList<EventFact> Facts { get; init; } = [];

    /// <summary>Gets how often it happened, and when it was settled.</summary>
    public string Often { get; init; } = "";

    /// <summary>Gets its tone.</summary>
    public required Tone Tone { get; init; }

    /// <summary>Gets whether it waits to be settled.</summary>
    public bool IsOpen { get; init; }

    /// <summary>Gets whether it came since the page was last read.</summary>
    public bool IsNew { get; init; }

    /// <summary>Gets whether its detail shows.</summary>
    public bool IsUnfolded { get; init; }

    /// <summary>Gets what shows its detail, or folds it.</summary>
    public required ICommand Understand { get; init; }

    /// <summary>Gets what settles it.</summary>
    public required ICommand Settle { get; init; }

    /// <summary>Gets what shows what the character did.</summary>
    public required ICommand Journal { get; init; }

    /// <summary>Gets what opens the profile it played, or the prices to confirm, if there is one to open.</summary>
    public ICommand? Open { get; init; }

    /// <summary>Gets what <see cref="Open"/> is called.</summary>
    public string OpenText { get; init; } = "";

    /// <summary>Gets what starts the activity again, when its character can play it now.</summary>
    public ICommand? Replay { get; init; }

    /// <summary>Gets what the button that starts it again says.</summary>
    public string ReplayText { get; init; } = "";

    /// <summary>Gets whether the activity can be started again from here.</summary>
    public bool CanReplay => Replay is not null;

    /// <summary>Gets whether there is something to open.</summary>
    public bool CanOpen => Open is not null;

    /// <summary>Gets whether something says why.</summary>
    public bool HasReason => Reason.Length > 0;
}
