using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Data.Achievements;

namespace D3B.App.ViewModels.Dofus;

/// <summary>A Dofus in the list, and how far the character is on its way (D716).</summary>
internal sealed partial class DofusRowViewModel : ObservableObject
{
    private readonly Action<DofusRowViewModel> _select;

    /// <summary>Gets the Dofus.</summary>
    public DofusSource Source { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its picture.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its level, in words.</summary>
    public string LevelText { get; init; } = "";

    /// <summary>Gets what it gives: its characteristics, then what it does in a fight.</summary>
    public IReadOnlyList<string> Effects { get; init; } = [];

    /// <summary>Gets what it gives, on a line; what it is, for a quest or an achievement.</summary>
    public string EffectText => IsGoal ? Origin : string.Join(" · ", Effects).ReplaceLineEndings(" ");

    /// <summary>Gets how it is obtained.</summary>
    public string Origin { get; init; } = "";

    /// <summary>Gets what it is called among the goals followed (D810).</summary>
    public string Key => Source.ItemId > 0 ? $"dofus:{Source.ItemId}" : Source.QuestId > 0 ? $"quest:{Source.QuestId}" : $"achievement:{Source.AchievementId}";

    /// <summary>Gets whether it is a quest or an achievement followed, which has no picture.</summary>
    public bool IsGoal => Source.ItemId is 0;

    /// <summary>Gets whether it is followed.</summary>
    [ObservableProperty]
    public partial bool IsFollowed { get; set; }

    /// <summary>Gets whether it shows on the right.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Gets the share of its steps done, in percent.</summary>
    [ObservableProperty]
    public partial double Share { get; private set; }

    /// <summary>Gets the steps done and all of them, or that it is held.</summary>
    [ObservableProperty]
    public partial string Standing { get; private set; } = "";

    /// <summary>Gets whether the character has it, or had it.</summary>
    [ObservableProperty]
    public partial bool IsDone { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="DofusRowViewModel"/> class.</summary>
    /// <param name="source">The Dofus.</param>
    /// <param name="name">Its name.</param>
    /// <param name="select">Shows it on the right.</param>
    public DofusRowViewModel(DofusSource source, string name, Action<DofusRowViewModel> select)
    {
        Source = source;
        Name = name;
        _select = select;
    }

    /// <summary>Says how far the character is.</summary>
    /// <param name="standing">It, in words.</param>
    /// <param name="share">The share of the steps done, from 0 to 1.</param>
    /// <param name="isDone">Whether the character has it, or had it.</param>
    public void Say(string standing, double share, bool isDone)
    {
        Standing = standing;
        Share = 100 * share;
        IsDone = isDone;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
