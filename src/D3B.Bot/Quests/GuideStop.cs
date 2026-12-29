using System.Collections.Frozen;

namespace D3B.Bot.Quests;

/// <summary>A position a quest's guide leads to, in the order it is read (D663).</summary>
/// <param name="X">Its column on the world map.</param>
/// <param name="Y">Its row.</param>
/// <param name="Npcs">The NPCs the text names there, by the game's ids: several share a name.</param>
public sealed record GuideStop(int X, int Y, FrozenSet<int> Npcs);
