using System.Runtime.InteropServices;

namespace D3B.Data.Quests;

/// <summary>What the client files quests under, most often a zone of the world (D643).</summary>
/// <param name="Id">The client's identifier.</param>
/// <param name="NameId">The text naming it, by identifier.</param>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct QuestCategory(int Id, int NameId)
{
    /// <summary>The wanted notices, taken at the boards of the militias.</summary>
    public const int Wanted = 6;

    /// <summary>The Almanax's offerings, one a day.</summary>
    public const int Almanax = 31;
}
