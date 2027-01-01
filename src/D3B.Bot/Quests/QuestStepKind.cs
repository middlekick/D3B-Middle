namespace D3B.Bot.Quests;

/// <summary>What a quest's step takes time for (D812). The database keeps the numbers.</summary>
public enum QuestStepKind
{
    /// <summary>Going to an NPC and talking to it.</summary>
    Talk = 0,

    /// <summary>Going to a place, and trying what is there.</summary>
    Place = 1,

    /// <summary>Finding a monster and beating it, for each one asked for, the journey apart.</summary>
    Fight = 2,

    /// <summary>A dungeon's room, the journey to its door apart.</summary>
    Room = 3,

    /// <summary>Crafting an item.</summary>
    Craft = 4,
}
