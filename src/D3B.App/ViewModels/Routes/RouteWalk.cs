using D3B.App.Localization;
using D3B.Bot.Harvesting;
using D3B.Studio.Assets;
using D3B.Studio.Routes;

namespace D3B.App.ViewModels.Routes;

/// <summary>What walking a route once takes, its actions apart (D808).</summary>
/// <param name="Changes">How many changes of map.</param>
/// <param name="Gaps">How many steps no way leads to.</param>
internal readonly record struct RouteWalk(int Changes, int Gaps)
{
    /// <summary>Gets the time, by the change of map measured on the owner's sessions.</summary>
    public TimeSpan Time => TimeSpan.FromSeconds(Changes * HarvestCircuits.ChangeSeconds);

    /// <summary>Counts a route's changes of map, there and back for a round trip.</summary>
    /// <param name="legs">The ways from step to step.</param>
    /// <param name="mode">How the route ends.</param>
    /// <returns>The walk.</returns>
    public static RouteWalk Of(IReadOnlyList<RouteLeg> legs, RouteMode mode)
    {
        var changes = legs.Where(leg => leg.Kind is RouteLegKind.Path).Sum(leg => leg.Between.Length + 1);

        return new RouteWalk(mode is RouteMode.RoundTrip ? changes * 2 : changes, legs.Count(leg => leg.Kind is RouteLegKind.Unreachable));
    }

    /// <summary>Says a time as minutes and seconds.</summary>
    /// <param name="time">The time.</param>
    /// <param name="localizer">The texts.</param>
    /// <returns>It.</returns>
    public static string Said(TimeSpan time, Localizer localizer)
    {
        return localizer.Format("RouteWalkTime", (int)time.TotalMinutes, time.Seconds.ToString("00", localizer.Culture));
    }
}
