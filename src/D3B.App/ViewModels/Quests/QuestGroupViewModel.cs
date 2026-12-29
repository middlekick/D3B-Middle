using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Quests;

/// <summary>A zone or a region on the left of the quests' tab, with how much of it the character finished (D647).</summary>
internal sealed partial class QuestGroupViewModel : ObservableObject
{
    private readonly Action<QuestGroupViewModel> _select;

    /// <summary>Gets the category's id, or <see langword="null"/> for every one.</summary>
    public int? Id { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets how many are finished of how many, or how many alone while no character says.</summary>
    [ObservableProperty]
    public partial string Count { get; private set; } = "";

    /// <summary>Gets the percentage finished.</summary>
    [ObservableProperty]
    public partial double Share { get; private set; }

    /// <summary>Gets whether every one is finished.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; private set; }

    /// <summary>Gets or sets whether the tab lists it.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="QuestGroupViewModel"/> class.</summary>
    /// <param name="id">The category's id, or <see langword="null"/> for every one.</param>
    /// <param name="name">Its name.</param>
    /// <param name="select">Lists it.</param>
    public QuestGroupViewModel(int? id, string name, Action<QuestGroupViewModel> select)
    {
        Id = id;
        Name = name;
        _select = select;
    }

    /// <summary>Says how much of it is finished.</summary>
    /// <param name="done">How many are, or <see langword="null"/> while no character says.</param>
    /// <param name="total">How many there are.</param>
    public void Say(int? done, int total)
    {
        Count = done is { } known ? $"{known} / {total}" : $"{total}";
        Share = total > 0 ? 100.0 * (done ?? 0) / total : 0;
        IsDone = done == total;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
