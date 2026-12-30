namespace D3B.Bot.Crafting;

/// <summary>How the opening of a workshop or a craft in it ended (D703).</summary>
public enum CraftOutcome
{
    /// <summary>The workshop is open, or what was crafted is in the bags.</summary>
    Done,

    /// <summary>The character was busy: nothing was asked.</summary>
    Busy,

    /// <summary>No workshop of the skill stands on the character's map.</summary>
    NoWorkshop,

    /// <summary>The server refused.</summary>
    Refused,

    /// <summary>The craft failed.</summary>
    Failed,

    /// <summary>The server never answered.</summary>
    NoAnswer,
}
