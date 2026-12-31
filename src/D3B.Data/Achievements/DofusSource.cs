using System.Runtime.InteropServices;

namespace D3B.Data.Achievements;

/// <summary>A Dofus and what gives it, as far as the client's tables tell (D715).</summary>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
/// <param name="ItemId">The item.</param>
/// <param name="AchievementId">The achievement whose reward it is, of the Dofus's own catalog; 0 when none gives it.</param>
/// <param name="QuestId">The quest whose step gives it; 0 when none does.</param>
/// <param name="PowerId">The text of what it does in a fight; 0 when it gives characteristics alone.</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct DofusSource(int ItemId, int AchievementId, int QuestId, int PowerId)
{
    /// <summary>Gets whether the client's tables say how it is obtained.</summary>
    public bool IsKnown => AchievementId > 0 || QuestId > 0;
}
