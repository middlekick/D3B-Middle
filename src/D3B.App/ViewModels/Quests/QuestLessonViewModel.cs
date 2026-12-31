using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Quests;

/// <summary>A quest's step the player showed: what was learnt of it, and what forgets it or puts it back (D773).</summary>
internal sealed partial class QuestLessonViewModel : ObservableObject
{
    private readonly QuestBook _book;
    private readonly QuestLesson _lesson;
    private readonly int _questId;
    private readonly TimeProvider _time;

    /// <summary>Gets the objective.</summary>
    public int ObjectiveId => _lesson.ObjectiveId;

    /// <summary>Gets the quest's name.</summary>
    public required string Quest { get; init; }

    /// <summary>Gets the step's name.</summary>
    public required string Step { get; init; }

    /// <summary>Gets what D3B does there, an act a line.</summary>
    public required string Acts { get; init; }

    /// <summary>Gets whether the step was forgotten, and can be put back until the list is read anew.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKnown))]
    public partial bool IsForgotten { get; private set; }

    /// <summary>Gets whether D3B waits to be shown the step again.</summary>
    [ObservableProperty]
    public partial bool IsWatched { get; private set; }

    /// <summary>Gets whether D3B still knows the step.</summary>
    public bool IsKnown => !IsForgotten;

    /// <summary>Initializes a new instance of the <see cref="QuestLessonViewModel"/> class.</summary>
    /// <param name="book">The steps learnt.</param>
    /// <param name="lesson">This one.</param>
    /// <param name="questId">Its quest.</param>
    /// <param name="time">The clock.</param>
    public QuestLessonViewModel(QuestBook book, QuestLesson lesson, int questId, TimeProvider time)
    {
        _book = book;
        _lesson = lesson;
        _questId = questId;
        _time = time;
    }

    [RelayCommand]
    private void Forget()
    {
        IsForgotten = true;
        _book.Forget(ObjectiveId);
    }

    // From now on, what the player does until the step is met is what D3B learns of it, as when a quest waits for it (D705).
    [RelayCommand]
    private void ShowAgain()
    {
        IsWatched = true;
        Forget();
        _book.Show(_questId, _time.GetUtcNow());
    }

    [RelayCommand]
    private void PutBack()
    {
        if (IsWatched)
            _book.Shown(_questId);

        IsWatched = false;
        IsForgotten = false;
        _book.Learn(_lesson);
    }
}
