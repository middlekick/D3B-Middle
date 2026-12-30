using System.Collections.Frozen;
using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>What an objective's own words, then its quest's guide, say of how to meet it (D677).</summary>
/// <param name="IsFight">Whether the objective's words ask for a fight.</param>
/// <param name="Prey">The monsters its words name, a family's all.</param>
/// <param name="Items">The items its words name.</param>
/// <param name="Npcs">The NPCs its words name, then those of the guide's steps for it.</param>
/// <param name="GuidedPrey">The monsters the guide's steps for it say to fight.</param>
/// <param name="Replies">The replies the guide quotes around its steps, each as its words joined.</param>
/// <param name="Places">The positions the guide leads to for it, in order; empty without a page.</param>
/// <param name="Others">The page's other positions, the likeliest first.</param>
public sealed record QuestLead(bool IsFight, ImmutableArray<int> Prey, ImmutableArray<int> Items, ImmutableArray<int> Npcs, ImmutableArray<int> GuidedPrey, FrozenSet<string> Replies, ImmutableArray<(int X, int Y)> Places, ImmutableArray<(int X, int Y)> Others);
