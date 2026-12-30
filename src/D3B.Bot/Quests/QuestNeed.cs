using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>An item quests ask for that may be bought or farmed beforehand (D686).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Count">How many the quests take together.</param>
/// <param name="Quests">The quests that take it.</param>
public sealed record QuestNeed(int ItemId, int Count, ImmutableArray<int> Quests);
