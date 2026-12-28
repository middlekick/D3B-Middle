using System.Runtime.InteropServices;

namespace D3B.Data.Quests;

/// <summary>A quest of the client's table (D643).</summary>
/// <remarks>
/// Its start criterion is a string, <see cref="QuestCatalog.CriterionOf"/>.
/// Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct Quest
{
    /// <summary>Gets the identifier, as the server names it.</summary>
    public int Id { get; init; }

    /// <summary>Gets the text naming it, by identifier.</summary>
    public int NameId { get; init; }

    /// <summary>Gets the category the client files it under.</summary>
    public int CategoryId { get; init; }

    /// <summary>Gets the level the client advises, the lowest.</summary>
    public int Level { get; init; }

    /// <summary>Gets the monster a wanted notice is about; 0 for another quest, or when no monster has the name the notice gives.</summary>
    public int WantedMonsterId { get; init; }

    /// <summary>Gets whether it takes the character through a dungeon.</summary>
    public bool IsDungeon { get; init; }

    /// <summary>Gets whether it may be done again.</summary>
    public bool Repeats { get; init; }

    /// <summary>Gets the first of its objectives in <see cref="QuestCatalog.Objectives"/>.</summary>
    public int FirstObjective { get; init; }

    /// <summary>Gets how many objectives its steps have, in the order they are made.</summary>
    public int ObjectiveCount { get; init; }

    /// <summary>Gets the first of the places it starts at in <see cref="QuestCatalog.Starts"/>.</summary>
    public int FirstStart { get; init; }

    /// <summary>Gets how many places it starts at.</summary>
    public int StartCount { get; init; }
}
