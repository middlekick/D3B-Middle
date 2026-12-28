namespace D3B.Bot.Quests;

/// <summary>Which quests the quests' activity does (D645).</summary>
public enum QuestMode
{
    /// <summary>The quests of the categories chosen, most often a zone's, and those chosen one by one.</summary>
    Chosen,

    /// <summary>The wanted notices: the notice taken from its board, the monster beaten, and brought back.</summary>
    Wanted,

    /// <summary>The Almanax's offering of the day (D646).</summary>
    Almanax,
}
