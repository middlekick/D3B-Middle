using System.Runtime.InteropServices;

namespace D3B.Data.Quests;

/// <summary>Where a quest starts: an NPC, on a map (D643).</summary>
/// <param name="MapId">The map.</param>
/// <param name="NpcId">The NPC, by id in the client's tables; not positive when the client names none.</param>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct QuestStart(long MapId, int NpcId);
