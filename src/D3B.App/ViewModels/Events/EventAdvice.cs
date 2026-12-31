using D3B.Storage.Events;

namespace D3B.App.ViewModels.Events;

/// <summary>What to do about an event, by what caused it rather than by its kind alone (D770).</summary>
internal static class EventAdvice
{
    /// <summary>Gets the name of the text that says what to do.</summary>
    /// <param name="happened">The event.</param>
    /// <returns>Its cause's text, or its kind's when the cause says no more.</returns>
    public static string KeyOf(KeptEvent happened)
    {
        ArgumentNullException.ThrowIfNull(happened);

        return "EventAdvice" + (happened.Kind is EventKind.Failed or EventKind.Restarted or EventKind.GivenUp && FamilyOf(happened.Reason?.Cause) is { } family ? family : happened.Kind.ToString());
    }

    // The modules name the same cause alike: a new one of a family is advised with no change here, and an unknown one as its kind.
    private static string? FamilyOf(string? cause)
    {
        return cause switch
        {
            null => null,
            "NotUnloaded" or "FailRefusedFull" or "FailNoPods" => "Full",
            "NoProgress" or "FailNoAnswer" or "FailClosed" or "FailScanClosed" => "Stuck",
            "WayShut" or "WayNone" or "FailUnreachable" or "FailNoPath" or "FailJourney" or "FailNoBank" or "FailNoHouse" => "Way",
            "FailNoKey" or "FailTooLow" or "FailFollowerNoKey" or "FailFollowerTooLow" or "FailFollowerTurnedAway" or "FailNoneEnterable" => "Dungeon",
            "FailUnknownDungeon" or "FailNoDungeon" or "FailZoneGone" or "FailNoZone" or "FailNowhere" or "FailNothing" or "FailNoPlace" or "FailNoMaster" => "Profile",
            "Unexpected" => "Unexpected",
            _ when cause.StartsWith("WayNeeds", StringComparison.Ordinal) => "Needs",
            _ when cause.StartsWith("FailStillFull", StringComparison.Ordinal) => "Full",
            _ when cause.StartsWith("FailStuck", StringComparison.Ordinal) || cause.EndsWith("NotOpened", StringComparison.Ordinal) => "Stuck",
            _ => null,
        };
    }
}
