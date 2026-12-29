using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Localization;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Quests;

/// <summary>Where the quests' activity of the character shown is: the quest under way, its step, those that follow and those that wait for the player (D662).</summary>
internal sealed partial class QuestRunViewModel : ObservableObject
{
    private const int MostShown = 25;

    private readonly Localizer _localizer;
    private (object? Agenda, object? Doing, object? Culture) _said;

    /// <summary>Gets whether the character plays quests now.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; private set; }

    /// <summary>Gets the name of the quest under way.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>Gets the step under way.</summary>
    [ObservableProperty]
    public partial string Step { get; private set; } = "";

    /// <summary>Gets what the bot does for it now.</summary>
    [ObservableProperty]
    public partial string Doing { get; private set; } = "";

    /// <summary>Gets whether it waits for the player.</summary>
    [ObservableProperty]
    public partial bool IsWaiting { get; private set; }

    /// <summary>Gets the guide's page read for it; null when none was.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGuide))]
    public partial Uri? Guide { get; private set; }

    /// <summary>Gets what the guide says to bring.</summary>
    [ObservableProperty]
    public partial string ToBring { get; private set; } = "";

    /// <summary>Gets the quests that follow, in order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNext))]
    public partial IReadOnlyList<string> Next { get; private set; } = [];

    /// <summary>Gets the quests set aside.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBlocked))]
    public partial IReadOnlyList<QuestBlockViewModel> Blocked { get; private set; } = [];

    public bool HasGuide => Guide is not null;

    public bool HasNext => Next.Count > 0;

    public bool HasBlocked => Blocked.Count > 0;

    public QuestRunViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    /// <summary>Reads where the activity is.</summary>
    /// <param name="activity">The activity; null when the character plays none, or another.</param>
    /// <param name="says">Who writes the bot's texts.</param>
    /// <param name="nameOf">Names a quest by its id.</param>
    /// <param name="stepOf">Says an objective of a quest, the one the character is at when the activity names none.</param>
    /// <param name="itemOf">Names an item.</param>
    public void Refresh(QuestActivity? activity, GameTextFormatter says, Func<int, string> nameOf, Func<int, int, string> stepOf, Func<int, string> itemOf)
    {
        IsOn = activity is not null;

        if (activity is null)
        {
            _said = default;

            return;
        }

        var agenda = activity.Agenda;
        var report = activity.Report;
        var said = (agenda, report, _localizer.Culture);

        // Both are written anew at each change: the same ones say the same thing.
        if (Equals(said, _said))
            return;

        _said = said;
        Title = agenda.QuestId > 0 ? nameOf(agenda.QuestId) : "";
        Step = agenda.QuestId > 0 ? stepOf(agenda.QuestId, agenda.ObjectiveId) : "";
        Doing = report is null ? "" : says.Say(report.Doing);
        IsWaiting = agenda.IsWaiting;
        Guide = agenda.Guide?.Link;
        ToBring = agenda.Guide is { ToBring.IsEmpty: false } page ? _localizer.Format("QuestsToBring", string.Join(", ", page.ToBring.Select(item => $"{item.Quantity} {itemOf(item.ItemId)}"))) : "";
        Next = [.. agenda.Next.Where(id => id != agenda.QuestId).Take(MostShown).Select(nameOf)];
        Blocked = [.. agenda.Blocked.Select(block => new QuestBlockViewModel(activity, block, nameOf(block.QuestId), says.Say(block.Reason), agenda.IsWaiting && agenda.QuestId == block.QuestId))];
    }
}
