namespace D3B.Bot.Quests;

/// <summary>A step on the way to a Dofus: a quest, or something an achievement asks for that is none (D717).</summary>
/// <param name="QuestId">The quest; 0 for a step that is none, or that the pack does not name.</param>
/// <param name="NameId">The text of the quest's name, or of what is asked.</param>
/// <param name="Automation">How much of it the bot does.</param>
public sealed record DofusStep(int QuestId, int NameId, QuestAutomation Automation)
{
    /// <summary>Gets whether the Dofus itself asks for it, rather than one of its quests.</summary>
    public bool IsAsked { get; init; }

    /// <summary>Gets whether it is done.</summary>
    public bool IsDone { get; init; }

    /// <summary>Gets whether the character has it under way.</summary>
    public bool IsUnderWay { get; init; }

    /// <summary>Gets the quest that waits for it, the first that asked; 0 when the goal itself does (D810).</summary>
    public int ForId { get; init; }

    /// <summary>Gets the monster to beat, for a step that asks for one; else 0 (D810).</summary>
    public int MonsterId { get; init; }

    /// <summary>Gets the item to hold, for a step that asks for one; else 0.</summary>
    public int ItemId { get; init; }
}
