using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Quests;

/// <summary>A character in game whose quests the tab may show, a row of its menu (D647).</summary>
internal sealed partial class QuestCharacterViewModel
{
    private readonly Action<BotViewModel> _select;

    /// <summary>Gets the character.</summary>
    public BotViewModel Bot { get; }

    /// <summary>Gets whether the tab shows it.</summary>
    public bool IsSelected { get; }

    /// <summary>Initializes a new instance of the <see cref="QuestCharacterViewModel"/> class.</summary>
    /// <param name="bot">The character.</param>
    /// <param name="isSelected">Whether the tab shows it.</param>
    /// <param name="select">Shows it.</param>
    public QuestCharacterViewModel(BotViewModel bot, bool isSelected, Action<BotViewModel> select)
    {
        Bot = bot;
        IsSelected = isSelected;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(Bot);
    }
}
