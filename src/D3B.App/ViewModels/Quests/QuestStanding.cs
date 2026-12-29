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

    /// <summary>Finished.</summary>
    Done,
}
