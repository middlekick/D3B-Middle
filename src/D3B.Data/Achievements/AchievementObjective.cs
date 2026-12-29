using System.Runtime.InteropServices;

namespace D3B.Data.Achievements;

/// <summary>What an achievement asks for: a monster beaten with a challenge won, a quest finished, or something else (D643, D647).</summary>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct AchievementObjective
{
    /// <summary>Gets the identifier, as the server names it.</summary>
    public int Id { get; init; }

    /// <summary>Gets the monster to beat with a challenge won; 0 for an objective that asks for something else, such as a level.</summary>
    public int MonsterId { get; init; }

    /// <summary>Gets the quest to finish; 0 for an objective that asks for something else.</summary>
    /// <remarks>An objective that any of several quests meets comes once for each, under the same identifier.</remarks>
    public int QuestId { get; init; }
}
