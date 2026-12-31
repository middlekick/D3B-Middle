using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Localization;
using D3B.Bot.Localization;
using D3B.Bot.Quests;
using D3B.Data.Quests;

namespace D3B.App.ViewModels.Quests;

/// <summary>The quests' steps the player showed, to read again, to show again or to forget (D773).</summary>
internal sealed partial class QuestLessonsViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private Dictionary<int, (int QuestId, QuestObjective Objective)>? _objectives;
    private IReadOnlyList<QuestLesson>? _read;
    private CultureInfo? _culture;

    /// <summary>Gets the steps, by quest: one forgotten stays, to be put back, until the page is opened again.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<QuestLessonViewModel> Rows { get; private set; } = [];

    /// <summary>Gets what the button that opens the list says, with how many there are.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>Gets whether nothing was learnt.</summary>
    public bool IsEmpty => Rows.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="QuestLessonsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public QuestLessonsViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    /// <summary>Reads the steps again when one was learnt or forgotten.</summary>
    /// <param name="book">The steps learnt.</param>
    /// <param name="quests">The game's quests.</param>
    /// <param name="says">Who writes the bot's texts.</param>
    /// <param name="questName">Names a quest.</param>
    /// <param name="stepName">Says an objective.</param>
    /// <param name="npcName">Names an NPC.</param>
    /// <param name="time">The clock.</param>
    public void Refresh(QuestBook book, QuestCatalog quests, GameTextFormatter says, Func<int, string> questName, Func<QuestObjective, string> stepName, Func<int, string> npcName, TimeProvider time)
    {
        if (ReferenceEquals(book.Lessons, _read) && _localizer.Culture.Equals(_culture))
            return;

        _objectives ??= Objectives(quests);
        _read = book.Lessons;
        _culture = _localizer.Culture;

        var known = _read.Select(lesson => RowOf(book, lesson, says, questName, stepName, npcName, time));

        // Rows keep their place while the list is open: what was just forgotten can still be put back.
        Rows = [.. known.Concat(Rows.Where(row => row.IsForgotten && !_read.Any(lesson => lesson.ObjectiveId == row.ObjectiveId))).OrderBy(row => row.Quest, StringComparer.Create(_localizer.Culture, true)).ThenBy(row => row.ObjectiveId)];
        Title = _localizer.Format("QuestLessons", _read.Count);
    }

    /// <summary>Lets go of the steps forgotten, as the page is opened again.</summary>
    public void Open()
    {
        Rows = [.. Rows.Where(row => row.IsKnown)];
    }

    private static Dictionary<int, (int QuestId, QuestObjective Objective)> Objectives(QuestCatalog quests)
    {
        var found = new Dictionary<int, (int, QuestObjective)>();

        foreach (var quest in quests.Quests.Span)
        {
            foreach (var objective in quests.ObjectivesOf(quest))
                found.TryAdd(objective.Id, (quest.Id, objective));
        }

        return found;
    }

    private QuestLessonViewModel RowOf(QuestBook book, QuestLesson lesson, GameTextFormatter says, Func<int, string> questName, Func<QuestObjective, string> stepName, Func<int, string> npcName, TimeProvider time)
    {
        var (questId, objective) = _objectives!.GetValueOrDefault(lesson.ObjectiveId);
        IReadOnlyList<QuestAct> acts = lesson.Acts.IsEmpty ? [new QuestAct(lesson.MapId, lesson.NpcId, lesson.ElementId, 0, lesson.Replies)] : lesson.Acts;

        return new QuestLessonViewModel(book, lesson, questId, time)
        {
            Quest = questId is 0 ? $"#{lesson.ObjectiveId}" : questName(questId),
            Step = questId is 0 ? "" : stepName(objective),
            Acts = string.Join(Environment.NewLine, acts.Select(act => ActOf(act, says, npcName))),
        };
    }

    private string ActOf(QuestAct act, GameTextFormatter says, Func<int, string> npcName)
    {
        string Said(GameTextValue value)
        {
            return says.Say(GameText.Of(LocalizedText.Invariant("{0}"), value));
        }

        var done = act.NpcId > 0 && act.Replies.IsEmpty ? _localizer.Format("QuestLessonTalk", npcName(act.NpcId))
            : act.NpcId > 0 ? _localizer.Format(act.Replies.Length is 1 ? "QuestLessonReplyOne" : "QuestLessonReplyOther", act.Replies.Length, npcName(act.NpcId))
            : act.ItemId > 0 ? _localizer.Format("QuestLessonItem", Said(GameTextValue.Item(act.ItemId)))
            : _localizer[act.ElementId > 0 ? "QuestLessonUse" : "QuestLessonGo"];

        return $"{Said(GameTextValue.Map(act.MapId))} : {done}";
    }
}
