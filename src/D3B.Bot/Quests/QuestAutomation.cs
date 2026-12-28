namespace D3B.Bot.Quests;

/// <summary>How much of a quest, or of one of its objectives, the bot does by itself (D645), the least first.</summary>
public enum QuestAutomation
{
    /// <summary>The bot does not know how: a craft, a dungeon, souls, or a text that names no place.</summary>
    Manual,

    /// <summary>The bot goes where the client's table says and tries what is there: an objective said by a text alone.</summary>
    Partial,

    /// <summary>The bot knows what to do: talk, bring, go, beat.</summary>
    Automatic,
}
