namespace D3B.Bot.Characters;

/// <summary>What a treasure hunt's step asks to find (D658).</summary>
public enum HuntStepKind
{
    /// <summary>Something no hunt captured asked.</summary>
    Unknown,

    /// <summary>Something drawn on a map.</summary>
    Clue,

    /// <summary>A Phorreur standing on a map.</summary>
    Phorreur,

    /// <summary>The chest, on the last flag's map.</summary>
    Chest,
}
