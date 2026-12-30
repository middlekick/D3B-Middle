namespace D3B.Bot.Archmonsters;

/// <summary>Where a character is with a soul "L'éternelle moisson" may ask for (D709).</summary>
public enum SoulStanding
{
    /// <summary>The quest asks for it, and the character neither holds it nor gave it.</summary>
    Missing,

    /// <summary>In the bags or the bank, whether or not the quest asks for it.</summary>
    Held,

    /// <summary>Given to the quest.</summary>
    Given,

    /// <summary>The quest never asks for it, and none is held.</summary>
    OutOfQuest,
}
