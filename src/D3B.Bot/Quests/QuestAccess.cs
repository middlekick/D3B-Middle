namespace D3B.Bot.Quests;

/// <summary>Whether a character may start a quest (D648).</summary>
public enum QuestAccess
{
    /// <summary>Not now: a condition fails that no quest the bot does would meet.</summary>
    Closed,

    /// <summary>Once other quests are done, all of which the bot does some of.</summary>
    Waiting,

    /// <summary>Perhaps: a condition asks what the bot does not know, such as an alignment.</summary>
    Unsure,

    /// <summary>Now.</summary>
    Open,
}
