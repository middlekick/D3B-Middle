using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Dofus;

/// <summary>A step left to the player: what to do, why the bot stopped, and how to go on (D811).</summary>
internal sealed partial class QuestHandViewModel
{
    private readonly Action<QuestHand> _done;
    private readonly Action<QuestHand> _resume;

    /// <summary>Gets the step.</summary>
    public QuestHand Hand { get; }

    /// <summary>Gets the quest's name.</summary>
    public required string Quest { get; init; }

    /// <summary>Gets what to do.</summary>
    public required string Todo { get; init; }

    /// <summary>Gets what stopped the bot.</summary>
    public required string Reason { get; init; }

    /// <summary>Gets whose it is, and since when it waits or when it was done.</summary>
    public required string When { get; init; }

    /// <summary>Gets whether it waits for the player.</summary>
    public bool IsOpen => Hand.IsOpen;

    /// <summary>Gets whether the bot may go on with the quest now.</summary>
    public bool CanResume { get; init; }

    /// <summary>Gets what going on does, or why it cannot.</summary>
    public required string ResumeTip { get; init; }

    /// <summary>Initializes a new instance of the <see cref="QuestHandViewModel"/> class.</summary>
    /// <param name="hand">The step.</param>
    /// <param name="done">Says it is done.</param>
    /// <param name="resume">Has the bot go on.</param>
    public QuestHandViewModel(QuestHand hand, Action<QuestHand> done, Action<QuestHand> resume)
    {
        Hand = hand;
        _done = done;
        _resume = resume;
    }

    [RelayCommand]
    private void Done()
    {
        _done(Hand);
    }

    [RelayCommand]
    private void Resume()
    {
        _resume(Hand);
    }
}
