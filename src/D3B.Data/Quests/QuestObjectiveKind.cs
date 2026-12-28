namespace D3B.Data.Quests;

/// <summary>What a quest's objective asks for, as the client numbers its types (D643).</summary>
/// <remarks>Read in the client's table of types; what each names is in <see cref="QuestObjective"/>.</remarks>
public enum QuestObjectiveKind
{
    /// <summary>What a text says, which the client gives nothing else of but, often, a map.</summary>
    Free = 0,

    /// <summary>Seeing an NPC.</summary>
    See = 1,

    /// <summary>Showing items to an NPC, which keeps none.</summary>
    Show = 2,

    /// <summary>Bringing items to an NPC, which takes them.</summary>
    Bring = 3,

    /// <summary>Discovering a map.</summary>
    DiscoverMap = 4,

    /// <summary>Discovering a sub-area.</summary>
    DiscoverSubArea = 5,

    /// <summary>Beating monsters in one fight.</summary>
    BeatAtOnce = 6,

    /// <summary>Going back to an NPC.</summary>
    Return = 9,

    /// <summary>Bringing back whom the character escorts.</summary>
    Escort = 10,

    /// <summary>Bringing monsters' souls to an NPC.</summary>
    BringSouls = 12,

    /// <summary>Beating monsters, however many fights it takes.</summary>
    Beat = 14,

    /// <summary>Beating monsters on a map.</summary>
    BeatOnMap = 16,

    /// <summary>Crafting items.</summary>
    Craft = 17,
}
