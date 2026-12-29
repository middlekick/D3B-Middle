using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Quests;

/// <summary>A quest the activity set aside, with what the player may ask of it (D662).</summary>
internal sealed partial class QuestBlockViewModel
{
    private readonly QuestActivity _activity;
    private readonly int _questId;

    /// <summary>Gets the quest's name.</summary>
    public string Name { get; }

    /// <summary>Gets what stopped it.</summary>
    public string Reason { get; }

    /// <summary>Gets whether the character has it: one it could not take has no step to show.</summary>
    public bool IsUnderWay { get; }

    /// <summary>Gets whether the activity waits for this one.</summary>
    public bool IsAwaited { get; }

    public QuestBlockViewModel(QuestActivity activity, QuestBlock block, string name, string reason, bool isAwaited)
    {
        _activity = activity;
        _questId = block.QuestId;
        Name = name;
        Reason = reason;
        IsUnderWay = block.IsUnderWay;
        IsAwaited = isAwaited;
    }

    [RelayCommand]
    private void Retry()
    {
        _activity.Retry(_questId);
    }

    [RelayCommand]
    private void Show()
    {
        _activity.WaitFor(_questId);
    }

    [RelayCommand]
    private void Pass()
    {
        _activity.Pass(_questId);
    }
}
