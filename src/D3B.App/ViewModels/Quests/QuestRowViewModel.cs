using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Quests;

/// <summary>A quest or an achievement of the quests' tab: its level, what the bot does of it, where the character stands, and its tick (D647).</summary>
internal sealed partial class QuestRowViewModel : ObservableObject
{
    private readonly Action _picked;
    private readonly Func<QuestRowViewModel, IReadOnlyList<QuestPartViewModel>>? _stepsOf;

    /// <summary>Gets the quest's or the achievement's id.</summary>
    public int Id { get; }

    /// <summary>Gets the category it is filed under.</summary>
    public int CategoryId { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its level.</summary>
    public int Level { get; }

    /// <summary>Gets its level, in words.</summary>
    public required string LevelText { get; init; }

    /// <summary>Gets how much of it the bot does.</summary>
    public QuestAutomation Automation { get; }

    /// <summary>Gets what shows it as a goal to follow.</summary>
    public Action<QuestRowViewModel>? Follows { get; init; }

    /// <summary>Gets how much of it the bot does, in words.</summary>
    public required string AutomationText { get; init; }

    /// <summary>Gets why it cannot be ticked, or what the bot does of it.</summary>
    public required string AutomationTip { get; init; }

    /// <summary>Gets what an achievement asks for; none for a quest.</summary>
    public IReadOnlyList<QuestPartViewModel> Parts { get; init; } = [];

    /// <summary>Gets whether it is one the bot takes when ticked, the character's standing aside.</summary>
    public required bool IsOffered { get; init; }

    /// <summary>Gets whether it has parts to show.</summary>
    /// <summary>Gets what else is known of it, shown under its name: a notice's monster, its zones and its board; null for none.</summary>
    public string? Detail { get; init; }

    public bool HasDetail => Detail is not null;

    /// <summary>Gets or sets whether a manual one may be ticked: the player said the bot may stop and ask for help.</summary>
    public bool TakesManual { get; set; }

    /// <summary>Gets what it asks for, as its opened row lists it: its parts, or its steps, read when it opens.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QuestPartViewModel> Shown { get; private set; } = [];

    public bool CanOpen => HasParts || _stepsOf is not null;

    public bool HasParts => Parts.Count > 0;

    /// <summary>Gets whether the bot does it alone.</summary>
    public bool IsAutomatic => Automation is QuestAutomation.Automatic;

    /// <summary>Gets whether the bot does some of it.</summary>
    public bool IsPartial => Automation is QuestAutomation.Partial;

    /// <summary>Gets where the character stands with it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDone), nameof(IsUnderWay), nameof(IsBarred))]
    public partial QuestStanding Standing { get; private set; }

    /// <summary>Gets where the character stands, in words; how many of its quests are done, for an achievement under way.</summary>
    [ObservableProperty]
    public partial string StandingText { get; private set; } = "";

    /// <summary>Gets which quests come first, or why it cannot begin (D648); <see langword="null"/> when nothing stands before it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string? Note { get; private set; }

    /// <summary>Gets the quests the bot does before it, in their order (D648).</summary>
    public IReadOnlyList<int> First { get; private set; } = [];

    /// <summary>Gets or sets whether it is ticked, for the bot to do.</summary>
    [ObservableProperty]
    public partial bool IsPicked { get; set; }

    /// <summary>Gets whether its parts show.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets whether the character finished it.</summary>
    public bool IsDone => Standing is QuestStanding.Done;

    /// <summary>Gets whether the character is on it.</summary>
    public bool IsUnderWay => Standing is QuestStanding.UnderWay;

    /// <summary>Gets whether it waits for others or is closed to the character.</summary>
    public bool IsBarred => Standing is QuestStanding.Waiting or QuestStanding.Closed;

    /// <summary>Gets whether something is said of what comes before it.</summary>
    public bool HasNote => Note is not null;

    /// <summary>Gets whether it can be ticked: all but one finished, and one the bot has nowhere to take from (D681).</summary>
    public bool CanPick => (IsOffered || IsUnderWay) && !IsDone;

    /// <summary>Gets whether the bot does some of what is left of it by itself, for the character as it stands.</summary>
    public bool IsAdvised => CanPick && Standing is not QuestStanding.Closed && (TakesManual || Automation is not QuestAutomation.Manual) && (!HasParts || Parts.Any(part => !part.IsDone && (TakesManual || part.Automation is not QuestAutomation.Manual)));

    /// <summary>Initializes a new instance of the <see cref="QuestRowViewModel"/> class.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="categoryId">The category it is filed under.</param>
    /// <param name="name">Its name.</param>
    /// <param name="level">Its level.</param>
    /// <param name="automation">How much of it the bot does.</param>
    /// <param name="picked">Hears that it was ticked or not.</param>
    /// <param name="stepsOf">Reads its steps, once its row opens; <see langword="null"/> when its parts are what it lists.</param>
    public QuestRowViewModel(int id, int categoryId, string name, int level, QuestAutomation automation, Action picked, Func<QuestRowViewModel, IReadOnlyList<QuestPartViewModel>>? stepsOf = null)
    {
        Id = id;
        CategoryId = categoryId;
        Name = name;
        Level = level;
        Automation = automation;
        _picked = picked;
        _stepsOf = stepsOf;
    }

    /// <summary>Says where the character stands with it; one with nothing left for the bot is no longer ticked.</summary>
    /// <param name="standing">Where it stands.</param>
    /// <param name="text">The same, in words.</param>
    /// <param name="note">Which quests come first, or why it cannot begin.</param>
    /// <param name="first">The quests the bot does before it.</param>
    public void Say(QuestStanding standing, string text, string? note = null, IReadOnlyList<int>? first = null)
    {
        Note = note;
        First = first ?? [];
        Standing = standing;
        StandingText = text;

        // Its parts may have moved while it stands where it did.
        OnPropertyChanged(nameof(CanPick));

        if (!CanPick)
            IsPicked = false;

        Read();
    }

    private void Read()
    {
        if (IsOpen)
            Shown = _stepsOf?.Invoke(this) ?? Parts;
    }

    partial void OnIsPickedChanged(bool value)
    {
        _picked();
    }

    // Its name ticks it as its box does.
    [RelayCommand]
    private void Pick()
    {
        IsPicked = CanPick && !IsPicked;
    }

    [RelayCommand]
    private void Follow()
    {
        Follows?.Invoke(this);
    }

    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
        Read();
    }
}
