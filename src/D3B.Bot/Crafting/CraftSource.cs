namespace D3B.Bot.Crafting;

/// <summary>Where an item the bags lack comes from, the best first of those that cost as much (D704).</summary>
public enum CraftSource
{
    /// <summary>A resource the character's professions gather.</summary>
    Harvest,

    /// <summary>A recipe of the character's professions.</summary>
    Craft,

    /// <summary>The monsters that drop it.</summary>
    Fight,

    /// <summary>The auction house.</summary>
    Buy,
}
