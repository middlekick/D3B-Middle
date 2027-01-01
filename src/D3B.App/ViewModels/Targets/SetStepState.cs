namespace D3B.App.ViewModels.Targets;

/// <summary>Where a result of a set stands (D829).</summary>
internal enum SetStepState
{
    /// <summary>The character has it.</summary>
    Done,

    /// <summary>The bot may bring it, for nothing or within the set's budget.</summary>
    Ready,

    /// <summary>It costs more than what the set's budget has left.</summary>
    TooDear,

    /// <summary>Nothing the bot knows brings it.</summary>
    ByHand,
}
