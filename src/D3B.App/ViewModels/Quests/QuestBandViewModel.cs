using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Quests;

/// <summary>A band of levels the quests' tab keeps to, or every level (D647).</summary>
internal sealed partial class QuestBandViewModel : ObservableObject
{
    private readonly Action<QuestBandViewModel> _select;

    /// <summary>Gets the lowest level.</summary>
    public int From { get; }

    /// <summary>Gets the highest level.</summary>
    public int To { get; }

    /// <summary>Gets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>Gets or sets whether the tab keeps to it.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="QuestBandViewModel"/> class.</summary>
    /// <param name="from">The lowest level.</param>
    /// <param name="to">The highest level.</param>
    /// <param name="select">Keeps to it.</param>
    public QuestBandViewModel(int from, int to, Action<QuestBandViewModel> select)
    {
        From = from;
        To = to;
        Name = $"{from}–{to}";
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
