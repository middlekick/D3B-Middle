namespace D3B.Bot.Characters;

/// <summary>A stack a house or a workshop shows beside the bags' own, the bank's and the haven bag's asked for (D698).</summary>
/// <param name="Stack">The stack, its quantity that of every place together.</param>
/// <param name="Carried">How many of its objects are in the bags.</param>
public sealed record SourcedItem(InventoryItem Stack, int Carried);
