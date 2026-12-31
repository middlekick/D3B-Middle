namespace D3B.Bot.Quests;

/// <summary>A condition the quests left of a Dofus ask of the character (D717).</summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Id">The profession or the item; 0 for any, or for a kind that names none.</param>
/// <param name="Level">The level asked for; 0 for a kind that has none.</param>
/// <param name="IsMet">Whether the character meets it; null when that is not known.</param>
/// <param name="QuestId">The first quest that asks for it.</param>
public sealed record DofusRequirement(DofusRequirementKind Kind, int Id, int Level, bool? IsMet, int QuestId);
