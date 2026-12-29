namespace D3B.Bot.Quests;

/// <summary>What the activity does once a quest it took cannot go on without the player (D662).</summary>
public enum QuestBlocking
{
    /// <summary>It waits for the player to do the step, and goes on after it.</summary>
    Wait,

    /// <summary>It goes on to the next one, while no more than so many are blocked.</summary>
    Next,
}
