using System.Runtime.InteropServices;

namespace D3B.Data.Quests;

/// <summary>An objective of a quest's step (D643).</summary>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct QuestObjective
{
    /// <summary>The coordinate of an objective the client gives no point of the world to.</summary>
    public const int NoCoordinate = int.MinValue;

    /// <summary>Gets the identifier, as the server names it.</summary>
    public int Id { get; init; }

    /// <summary>Gets the step it is of, as the server names it.</summary>
    public int StepId { get; init; }

    /// <summary>Gets what it asks for, by the client's type; a type <see cref="QuestObjectiveKind"/> does not name is one no bot does.</summary>
    public QuestObjectiveKind Kind { get; init; }

    /// <summary>Gets what it is about: a text for <see cref="QuestObjectiveKind.Free"/> and <see cref="QuestObjectiveKind.DiscoverMap"/>, a sub-area, a monster, an item to craft, else an NPC.</summary>
    public int Target { get; init; }

    /// <summary>Gets the item an NPC is shown or brought, else how many monsters are beaten.</summary>
    public int Detail { get; init; }

    /// <summary>Gets how many items an NPC is shown or brought.</summary>
    public int Count { get; init; }

    /// <summary>Gets the map it happens on; 0 when the client gives none.</summary>
    public long MapId { get; init; }

    /// <summary>Gets the horizontal coordinate it happens at; <see cref="NoCoordinate"/> when the client gives none.</summary>
    public int X { get; init; }

    /// <summary>Gets the vertical coordinate it happens at; <see cref="NoCoordinate"/> when the client gives none.</summary>
    public int Y { get; init; }

    /// <summary>Gets whether it is met by talking to the NPC <see cref="Target"/> names.</summary>
    public bool IsTalk => Kind is QuestObjectiveKind.See or QuestObjectiveKind.Show or QuestObjectiveKind.Bring or QuestObjectiveKind.Return or QuestObjectiveKind.BringSouls;

    /// <summary>Gets whether it is met by beating the monster <see cref="Target"/> names.</summary>
    public bool IsFight => Kind is QuestObjectiveKind.Beat or QuestObjectiveKind.BeatAtOnce or QuestObjectiveKind.BeatOnMap;

    /// <summary>Gets whether it takes items the character must hold: <see cref="Count"/> of <see cref="Detail"/>.</summary>
    public bool TakesItems => Kind is QuestObjectiveKind.Show or QuestObjectiveKind.Bring;

    /// <summary>Gets whether it is met at a place, by whom or what stands there, rather than by a fight or a craft.</summary>
    public bool IsPlaced => Kind is QuestObjectiveKind.Free or QuestObjectiveKind.Escort or QuestObjectiveKind.See or QuestObjectiveKind.Show or QuestObjectiveKind.Bring or QuestObjectiveKind.Return or QuestObjectiveKind.DiscoverMap;
}
