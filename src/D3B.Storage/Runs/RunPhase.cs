namespace D3B.Storage.Runs;

/// <summary>What a run's time went to (D778).</summary>
/// <remarks>Kept by number: a value is added at the end, and none is ever given another meaning.</remarks>
public enum RunPhase
{
    /// <summary>The fights, placement included.</summary>
    Fight = 0,

    /// <summary>The walks and the changes of map, towards a group or a resource as towards a zone.</summary>
    Travel = 1,

    /// <summary>The bank and the chests, the way there included.</summary>
    Bank = 2,

    /// <summary>The waits: the bot cannot act, its activity waits on purpose, or the computer slept.</summary>
    Wait = 3,

    /// <summary>What put the character back in order after an interruption or a failure.</summary>
    Blocked = 4,

    /// <summary>The rest: the harvests, the crafts, the dialogs, the choice of what comes next.</summary>
    Work = 5,
}
