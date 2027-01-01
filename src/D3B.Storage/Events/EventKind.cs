namespace D3B.Storage.Events;

/// <summary>What happened to a character while D3B ran (D759).</summary>
public enum EventKind
{
    /// <summary>Its activity ended as it should.</summary>
    Done = 0,

    /// <summary>Its activity stopped on an error.</summary>
    Failed = 1,

    /// <summary>Its activity ended with its bags still full.</summary>
    Full = 2,

    /// <summary>It was disconnected while it played.</summary>
    Disconnected = 3,

    /// <summary>The player took it over, so that the bot waits.</summary>
    Paused = 4,

    /// <summary>A fight cut an activity that seeks none.</summary>
    Attacked = 5,

    /// <summary>Its activity met an error and began anew.</summary>
    Restarted = 6,

    /// <summary>Something is to be settled for its activity to go well.</summary>
    ToSettle = 7,

    /// <summary>A price out of the ordinary waits for the owner's answer.</summary>
    ToConfirm = 8,

    /// <summary>It gained a level.</summary>
    LevelUp = 9,

    /// <summary>D3B closed all at once while its activity went on (D771).</summary>
    Cut = 10,

    /// <summary>Its sequence gave a step up after the same failure again and again, and went on (D768).</summary>
    GivenUp = 11,

    /// <summary>Something its activity uses up is running out (D777).</summary>
    RunningOut = 12,
}
