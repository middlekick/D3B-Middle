namespace D3B.Bot.Settings;

/// <summary>What a section's settings are about, which its icon and colour follow (D695).</summary>
public enum SettingTopic
{
    /// <summary>Neither of the others: what the settings change, or none said.</summary>
    General,

    /// <summary>What to do: the monsters, the resources, the dungeons, the quests.</summary>
    Goal,

    /// <summary>Where to do it: the zone, the sub-areas, the zaaps between them.</summary>
    Place,

    /// <summary>What comes back, and when: the bank, the pods, what is kept.</summary>
    Bank,

    /// <summary>Staying alive: healing, the food.</summary>
    Care,

    /// <summary>The fights themselves: their challenges, who plays them.</summary>
    Fight,

    /// <summary>What a fight may capture: the souls, the mounts.</summary>
    Capture,

    /// <summary>What happens once something goes wrong, or once the job is done.</summary>
    Failure,

    /// <summary>A quantity: how many, how much.</summary>
    Quantity,

    /// <summary>A price or a gain.</summary>
    Price,

    /// <summary>The rest: rare switches that fit nowhere else.</summary>
    Options,
}
