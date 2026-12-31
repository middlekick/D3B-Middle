namespace D3B.Storage.Runs;

/// <summary>The part of a run a period holds, and what it brought then (D738).</summary>
/// <param name="Run">The run.</param>
/// <param name="From">When the part begins.</param>
/// <param name="To">When it ends.</param>
/// <param name="Brought">What it brought, as of <paramref name="To"/>.</param>
/// <param name="IsEstimated">Whether the run was cut where nothing was noted: its figures are then shared by the time.</param>
public sealed record RunSlice(RunRecord Run, DateTimeOffset From, DateTimeOffset To, RunMark Brought, bool IsEstimated)
{
    // The recorder looks every few seconds: a mark this close to a cut was made for it.
    private static readonly TimeSpan _close = TimeSpan.FromMinutes(1);

    /// <summary>Gets how long the part lasted.</summary>
    public TimeSpan Duration => To - From;

    /// <summary>Takes the part of a run between two times.</summary>
    /// <param name="run">The run.</param>
    /// <param name="from">When the period begins.</param>
    /// <param name="to">When it ends.</param>
    /// <returns>The part, or <see langword="null"/> when the run holds nothing of the period.</returns>
    public static RunSlice? Of(RunRecord run, DateTimeOffset from, DateTimeOffset to)
    {
        ArgumentNullException.ThrowIfNull(run);

        var (began, ended) = (run.StartedAt, run.StoppedAt);

        if (began >= to || (ended <= from && began < from))
            return null;

        var (start, isStartEstimated) = began >= from ? (new RunMark(began, 0, 0, 0, 0, 0, []), false) : At(run, from);
        var (end, isEndEstimated) = ended <= to ? (EndOf(run), false) : At(run, to);
        var items = end.Items.Select(pair => KeyValuePair.Create(pair.Key, pair.Value - start.Items.GetValueOrDefault(pair.Key))).Where(pair => pair.Value > 0).ToDictionary();

        return new RunSlice(
            run,
            began >= from ? began : from,
            ended <= to ? ended : to,
            new RunMark(end.At, end.Kamas - start.Kamas, end.Experience - start.Experience, end.Won - start.Won, end.Lost - start.Lost, end.Deaths - start.Deaths, items) { Aside = end.Aside - start.Aside },
            isStartEstimated || isEndEstimated);
    }

    /// <summary>Tells how long at least one of several parts lasted: two characters playing at once play the same hour.</summary>
    /// <param name="slices">The parts.</param>
    /// <returns>The time.</returns>
    public static TimeSpan RealTime(IEnumerable<RunSlice> slices)
    {
        ArgumentNullException.ThrowIfNull(slices);

        var time = TimeSpan.Zero;
        var until = DateTimeOffset.MinValue;

        foreach (var slice in slices.OrderBy(slice => slice.From))
        {
            if (slice.To <= until)
                continue;

            time += slice.To - (slice.From > until ? slice.From : until);
            until = slice.To;
        }

        return time;
    }

    /// <summary>Adds the time of several parts, each character's counted.</summary>
    /// <param name="slices">The parts.</param>
    /// <returns>The time.</returns>
    public static TimeSpan AddedTime(IEnumerable<RunSlice> slices)
    {
        ArgumentNullException.ThrowIfNull(slices);

        return TimeSpan.FromTicks(slices.Sum(slice => slice.Duration.Ticks));
    }

    private static RunMark EndOf(RunRecord run)
    {
        return new RunMark(run.StoppedAt, run.Kamas, run.Experience, run.FightsWon, run.FightsLost, run.Deaths, run.Items) { Aside = run.Received - run.Costs };
    }

    // What the run had brought by a time within it: what was noted then, else what the time between two notes makes of it.
    private static (RunMark Mark, bool IsEstimated) At(RunRecord run, DateTimeOffset at)
    {
        var near = run.Marks.Where(mark => (mark.At - at).Duration() <= _close).MinBy(mark => (mark.At - at).Duration());

        if (near is not null)
            return (near, false);

        var before = run.Marks.LastOrDefault(mark => mark.At < at) ?? new RunMark(run.StartedAt, 0, 0, 0, 0, 0, []);
        var after = run.Marks.FirstOrDefault(mark => mark.At > at) ?? EndOf(run);
        var share = after.At > before.At ? (at - before.At) / (after.At - before.At) : 0;

        return (
            new RunMark(
                at,
                Between(before.Kamas, after.Kamas),
                Between(before.Experience, after.Experience),
                (int)Between(before.Won, after.Won),
                (int)Between(before.Lost, after.Lost),
                (int)Between(before.Deaths, after.Deaths),
                after.Items.ToDictionary(pair => pair.Key, pair => Between(before.Items.GetValueOrDefault(pair.Key), pair.Value)))
            { Aside = Between(before.Aside, after.Aside) },
            true);

        long Between(long from, long to)
        {
            return from + (long)Math.Round((to - from) * share);
        }
    }
}
