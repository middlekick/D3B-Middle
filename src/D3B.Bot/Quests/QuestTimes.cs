using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>How long the quests' steps took, by what they are, which the time left of a goal is drawn from (D812). One per host.</summary>
/// <remarks>Read and written from any thread. The storage keeps it from one run to the next.</remarks>
public sealed class QuestTimes
{
    /// <summary>How many steps of a kind are to be measured before their times are believed.</summary>
    public const int Enough = 5;

    private const int MostKept = 60;

    private ImmutableDictionary<QuestStepKind, ImmutableList<QuestTime>> _times = ImmutableDictionary<QuestStepKind, ImmutableList<QuestTime>>.Empty;

    /// <summary>Raised when a step was measured. Raised on the character's thread: a handler must not wait.</summary>
    public event Action<QuestTime>? Measured;

    /// <summary>Gets what the kinds count for until they are measured: a journey of some 25 maps at the circuits' pace, a fight of eight turns and its pause.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The round figure.</returns>
    public static TimeSpan RoundOf(QuestStepKind kind)
    {
        return kind is QuestStepKind.Fight or QuestStepKind.Room ? TimeSpan.FromMinutes(2) : TimeSpan.FromSeconds(90);
    }

    /// <summary>Tells whether enough steps of a kind were measured.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>Whether its time is a measured one.</returns>
    public bool IsMeasured(QuestStepKind kind)
    {
        return _times.TryGetValue(kind, out var kept) && kept.Count >= Enough;
    }

    /// <summary>Gets how long a step of a kind takes.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The middle of the steps measured, between a quarter and three quarters of them; before, the round figure, from half to twice it.</returns>
    public QuestSpan Of(QuestStepKind kind)
    {
        if (!IsMeasured(kind))
        {
            var round = RoundOf(kind);

            return new QuestSpan(round / 2, round, round * 2);
        }

        var sorted = _times[kind].Select(time => time.Seconds).Order().ToList();

        TimeSpan At(double share)
        {
            return TimeSpan.FromSeconds(sorted[(int)(share * (sorted.Count - 1))]);
        }

        return new QuestSpan(At(0.25), At(0.5), At(0.75));
    }

    /// <summary>Notes how long a step took.</summary>
    /// <param name="time">It.</param>
    public void Note(QuestTime time)
    {
        Remember([time]);
        Measured?.Invoke(time);
    }

    /// <summary>Takes back times, such as those the database kept, telling nobody: the last ones of each kind stay.</summary>
    /// <param name="times">Them, the oldest first.</param>
    public void Remember(IEnumerable<QuestTime> times)
    {
        ArgumentNullException.ThrowIfNull(times);

        foreach (var time in times)
        {
            ImmutableInterlocked.AddOrUpdate(ref _times, time.Kind, [time], (_, kept) => kept.Count < MostKept ? kept.Add(time) : kept.RemoveAt(0).Add(time));
        }
    }
}
