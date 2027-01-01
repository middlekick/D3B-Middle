using D3B.App.Localization;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Statistics;

/// <summary>Says what the sessions' time went to (D778).</summary>
internal static class PhaseText
{
    /// <summary>Gets each phase's share of the time, the longest first.</summary>
    /// <param name="runs">The sessions; those that did not count their time are left out.</param>
    /// <returns>The phases, their shares from 0 to 1 and their times.</returns>
    public static IReadOnlyList<(RunPhase Phase, double Share, TimeSpan Time)> Shares(IEnumerable<RunRecord> runs)
    {
        var times = runs.SelectMany(run => run.Times).GroupBy(pair => pair.Key).Select(phase => (Phase: (RunPhase)phase.Key, Seconds: phase.Sum(pair => pair.Value))).Where(phase => phase.Seconds > 0).ToList();
        var total = (double)times.Sum(phase => phase.Seconds);

        return [.. times.OrderByDescending(phase => phase.Seconds).Select(phase => (phase.Phase, phase.Seconds / total, TimeSpan.FromSeconds(phase.Seconds)))];
    }

    /// <summary>Says each phase's share, such as "fight 62 % · travel 20 %".</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="runs">The sessions.</param>
    /// <returns>The shares, empty when no session counted its time.</returns>
    public static string Of(Localizer localizer, IEnumerable<RunRecord> runs)
    {
        return string.Join(" · ", Shares(runs).Where(phase => phase.Share >= 0.005).Select(phase => $"{localizer[$"Phase{phase.Phase}"]} {phase.Share.ToString("P0", localizer.Culture)}"));
    }
}
