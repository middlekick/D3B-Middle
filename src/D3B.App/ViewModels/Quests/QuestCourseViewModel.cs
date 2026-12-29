using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Quests;

/// <summary>A ready-made course: every quest of a zone the bot has a lead for, ticked at once (D662).</summary>
internal sealed partial class QuestCourseViewModel
{
    private readonly Action<int> _pick;

    /// <summary>Gets the category whose quests it ticks.</summary>
    public int CategoryId { get; }

    /// <summary>Gets its name, the game's own.</summary>
    public string Name { get; }

    public QuestCourseViewModel(int categoryId, string name, Action<int> pick)
    {
        CategoryId = categoryId;
        Name = name;
        _pick = pick;
    }

    [RelayCommand]
    private void Pick()
    {
        _pick(CategoryId);
    }
}
