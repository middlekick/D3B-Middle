namespace D3B.Engine.Tactics;

/// <summary>How much a challenge asks of the fighter playing, which a profile chooses the most of (D633).</summary>
public enum ChallengeDifficulty
{
    /// <summary>What a turn keeps by itself, or by an order of the blows (D466, D497).</summary>
    Easy,

    /// <summary>What hangs on where a kill is made, or on what the allies struck and killed.</summary>
    Medium,

    /// <summary>What makes most turns wait: a kill in one turn, two at once, by the weapon alone.</summary>
    Hard,
}
