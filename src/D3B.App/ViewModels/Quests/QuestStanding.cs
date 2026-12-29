namespace D3B.App.ViewModels.Quests;

/// <summary>Where a character stands with a quest or an achievement (D647).</summary>
internal enum QuestStanding
{
    /// <summary>Not known: no character is in game, or the server has not listed its quests yet.</summary>
    Unknown,

    /// <summary>Not begun.</summary>
    ToDo,

    /// <summary>Under way.</summary>
    UnderWay,

    /// <summary>Not begun, and waiting for other quests the bot does first (D648).</summary>
    Waiting,

    /// <summary>Not begun, and closed to this character for now: its level, its class, or a quest the bot cannot do (D648).</summary>
    Closed,

    /// <summary>Finished.</summary>
    Done,
}
