using System.Collections.Frozen;

namespace D3B.Bot.Quests;

/// <summary>A sentence of a quest's guide, as what it names, never as its text (D677).</summary>
/// <param name="At">The position it names, else the last one named before it; null before the first.</param>
/// <param name="Words">Its words, without accents nor plurals.</param>
/// <param name="Npcs">The NPCs it names, by the game's ids: several share a name.</param>
/// <param name="Monsters">The monsters it names, by the game's ids, those of a family it names by its first word too.</param>
/// <param name="Replies">The replies it quotes, each as its words joined.</param>
/// <param name="IsFight">Whether it tells of a fight.</param>
public sealed record GuideStep((int X, int Y)? At, FrozenSet<string> Words, FrozenSet<int> Npcs, FrozenSet<int> Monsters, FrozenSet<string> Replies, bool IsFight);
