using D3B.Bot.Localization;

namespace D3B.Bot.Quests;

/// <summary>A quest the activity set aside (D662).</summary>
/// <param name="QuestId">The quest.</param>
/// <param name="Reason">What stopped it.</param>
/// <param name="IsUnderWay">Whether the character has it, rather than could not take it.</param>
public sealed record QuestBlock(int QuestId, GameText Reason, bool IsUnderWay);
