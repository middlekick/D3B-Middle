using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>What was learned of quests by watching them done: how each objective was met, and which notice hangs where (D664, D665).</summary>
/// <remarks>Read and written from any thread. The storage keeps it from one run to the next.</remarks>
public sealed class QuestBook
{
    private readonly Lock _lock = new();
    private readonly Dictionary<int, QuestLesson> _lessons = [];
    private readonly Dictionary<int, DateTimeOffset> _shown = [];
    private ImmutableDictionary<int, WantedNotice> _notices;
    private IReadOnlyList<QuestLesson>? _listed;

    /// <summary>Gets how long the steps took (D812).</summary>
    public QuestTimes Times { get; } = new();

    /// <summary>Gets the steps left to the player (D811).</summary>
    public QuestHands Hands { get; } = new();

    /// <summary>Gets the notices known, by the quest each starts: those measured, and those learned.</summary>
    public IReadOnlyDictionary<int, WantedNotice> Notices => Volatile.Read(ref _notices);

    /// <summary>Gets the steps learnt, by objective; the same list as long as none changes (D773).</summary>
    public IReadOnlyList<QuestLesson> Lessons
    {
        get
        {
            lock (_lock)
                return _listed ??= [.. _lessons.Values.OrderBy(lesson => lesson.ObjectiveId)];
        }
    }

    /// <summary>Raised when an objective was met in a way not known yet.</summary>
    public event Action<QuestLesson>? LessonLearned;

    /// <summary>Raised as a step learnt is forgotten, by the player's hand (D773).</summary>
    public event Action<int>? LessonForgotten;

    /// <summary>Raised when a notice was read where none was known.</summary>
    public event Action<WantedNotice>? NoticeLearned;

    /// <summary>Initializes a new instance of the <see cref="QuestBook"/> class.</summary>
    /// <param name="notices">The notices it begins with; null, those measured.</param>
    public QuestBook(IReadOnlyList<WantedNotice>? notices = null)
    {
        _notices = (notices ?? WantedNotice.Measured).ToImmutableDictionary(notice => notice.QuestId);
    }

    /// <summary>Gets how an objective was met last.</summary>
    /// <param name="objectiveId">The objective.</param>
    /// <returns>The lesson; null when it was never seen met.</returns>
    public QuestLesson? LessonOf(int objectiveId)
    {
        lock (_lock)
            return _lessons.GetValueOrDefault(objectiveId);
    }

    /// <summary>Learns how an objective was met: the last way seen replaces the one before.</summary>
    /// <param name="lesson">The lesson.</param>
    public void Learn(QuestLesson lesson)
    {
        if (Remember(lesson))
            LessonLearned?.Invoke(lesson);
    }

    /// <summary>Forgets a step learnt: the bot looks for it by itself again, or waits to be shown (D773).</summary>
    /// <param name="objectiveId">The objective.</param>
    /// <returns>What was learnt, which <see cref="Learn(QuestLesson)"/> puts back; <see langword="null"/> when nothing was.</returns>
    public QuestLesson? Forget(int objectiveId)
    {
        QuestLesson? forgotten;

        lock (_lock)
        {
            if (!_lessons.Remove(objectiveId, out forgotten))
                return null;

            _listed = null;
        }

        LessonForgotten?.Invoke(objectiveId);

        return forgotten;
    }

    /// <summary>Has all that is done from now on kept for the quest's next step: the player shows it (D705).</summary>
    /// <param name="questId">The quest.</param>
    /// <param name="now">Now.</param>
    public void Show(int questId, DateTimeOffset now)
    {
        lock (_lock)
            _shown.TryAdd(questId, now);
    }

    /// <summary>Tells since when the player shows a quest's step.</summary>
    /// <param name="questId">The quest.</param>
    /// <returns>Since when; null when he does not.</returns>
    public DateTimeOffset? ShownSince(int questId)
    {
        lock (_lock)
            return _shown.TryGetValue(questId, out var since) ? since : null;
    }

    /// <summary>Says the player shows a quest no more.</summary>
    /// <param name="questId">The quest.</param>
    public void Shown(int questId)
    {
        lock (_lock)
            _shown.Remove(questId);
    }

    /// <summary>Learns where a notice hangs.</summary>
    /// <param name="notice">The notice.</param>
    public void Learn(WantedNotice notice)
    {
        if (Remember(notice))
            NoticeLearned?.Invoke(notice);
    }

    /// <summary>Takes a lesson back from the storage, telling nobody.</summary>
    /// <param name="lesson">The lesson.</param>
    /// <returns>Whether it was not known.</returns>
    public bool Remember(QuestLesson lesson)
    {
        ArgumentNullException.ThrowIfNull(lesson);

        lock (_lock)
        {
            // What the player showed whole is not replaced by the one act seen as it is done again (D705).
            if (_lessons.TryGetValue(lesson.ObjectiveId, out var known) && (lesson.Equals(known) || (lesson.Acts.IsEmpty && !known.Acts.IsEmpty)))
                return false;

            _lessons[lesson.ObjectiveId] = lesson;
            _listed = null;

            return true;
        }
    }

    /// <summary>Takes a notice back from the storage, telling nobody.</summary>
    /// <param name="notice">The notice.</param>
    /// <returns>Whether it was not known.</returns>
    public bool Remember(WantedNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);

        lock (_lock)
        {
            if (notice.Equals(_notices.GetValueOrDefault(notice.QuestId)))
                return false;

            Volatile.Write(ref _notices, _notices.SetItem(notice.QuestId, notice));

            return true;
        }
    }
}
