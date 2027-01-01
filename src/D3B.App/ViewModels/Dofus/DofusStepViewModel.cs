using Avalonia;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Dofus;

/// <summary>A step on the way to a goal, in its order or under the one that waits for it (D716, D810).</summary>
internal sealed partial class DofusStepViewModel
{
    private const double StepWidth = 18;

    private readonly Action _toggle;

    /// <summary>Gets the quest; none for a step that is no quest.</summary>
    public IReadOnlyList<int> Quests { get; init; } = [];

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets how much of it the bot does.</summary>
    public QuestAutomation Automation { get; init; }

    /// <summary>Gets its level and how much of it the bot does, in words.</summary>
    public required string AutomationText { get; init; }

    /// <summary>Gets what to do for it, or what it waits for; empty when there is nothing to say.</summary>
    public string Hint { get; init; } = "";

    /// <summary>Gets whether there is something to say of it.</summary>
    public bool HasHint => Hint.Length > 0;

    /// <summary>Gets whether it is done.</summary>
    public bool IsDone { get; init; }

    /// <summary>Gets whether the character is on it.</summary>
    public bool IsCurrent { get; init; }

    /// <summary>Gets how deep it hangs: 0 for what the goal itself asks for.</summary>
    public int Depth { get; init; }

    /// <summary>Gets the room before it.</summary>
    public Thickness Indent => new(Depth * StepWidth, 3, 0, 3);

    /// <summary>Gets whether steps hang under it.</summary>
    public bool CanFold { get; init; }

    /// <summary>Gets whether those under it show.</summary>
    public bool IsOpen { get; init; }

    /// <summary>Initializes a new instance of the <see cref="DofusStepViewModel"/> class.</summary>
    /// <param name="toggle">Shows or hides those under it.</param>
    public DofusStepViewModel(Action toggle)
    {
        _toggle = toggle;
    }

    [RelayCommand]
    private void Toggle()
    {
        _toggle();
    }
}
