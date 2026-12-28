using System.Runtime.InteropServices;

namespace D3B.Data.Achievements;

/// <summary>An achievement of the client's table that asks for monsters beaten with a challenge won (D643).</summary>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct Achievement
{
    /// <summary>Gets the identifier, as the server names it.</summary>
    public int Id { get; init; }

    /// <summary>Gets the text naming it, by identifier.</summary>
    public int NameId { get; init; }

    /// <summary>Gets the category the client files it under, by which the server is asked how far it is.</summary>
    public int CategoryId { get; init; }

    /// <summary>Gets the level the client gives it.</summary>
    public int Level { get; init; }

    /// <summary>Gets the first of its objectives in <see cref="AchievementCatalog.Objectives"/>.</summary>
    public int FirstObjective { get; init; }

    /// <summary>Gets how many objectives it has.</summary>
    public int ObjectiveCount { get; init; }
}
