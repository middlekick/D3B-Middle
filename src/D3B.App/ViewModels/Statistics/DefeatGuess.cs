namespace D3B.App.ViewModels.Statistics;

/// <summary>What may explain a defeat: a supposition drawn from its figures, never a fact (D804).</summary>
internal enum DefeatGuess
{
    /// <summary>The character began it hurt.</summary>
    BeganHurt,

    /// <summary>One round took half of its life.</summary>
    Burst,

    /// <summary>One monster, among others, did most of it.</summary>
    OneStriker,

    /// <summary>Most of the other team's life was left.</summary>
    TooStrong,

    /// <summary>Almost none of the other team's life was left.</summary>
    Close,

    /// <summary>It lasted longer than the same dungeon's fights won.</summary>
    Long,
}
