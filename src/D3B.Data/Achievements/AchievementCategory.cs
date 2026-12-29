using System.Runtime.InteropServices;

namespace D3B.Data.Achievements;

/// <summary>A category the client files achievements under, the region of their monsters or the zone of their quests (D647).</summary>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
/// <param name="Id">The identifier, as <see cref="Achievement.CategoryId"/> names it.</param>
/// <param name="NameId">The text of its name.</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct AchievementCategory(int Id, int NameId);
