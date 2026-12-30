using Avalonia.Media;

namespace D3B.App.ViewModels.Quests;

/// <summary>An item to have before the ticked quests start (D686).</summary>
internal sealed record QuestNeedViewModel
{
    /// <summary>Gets its icon, or <see langword="null"/> when the pack holds none.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets how many are held out of how many asked for.</summary>
    public required string Count { get; init; }

    /// <summary>Gets how many are missing.</summary>
    public required long Missing { get; init; }

    /// <summary>Gets whether the character has them all.</summary>
    public bool IsHeld => Missing is 0;

    /// <summary>Gets where it comes from.</summary>
    public string Where { get; init; } = "";

    /// <summary>Gets what those missing cost at the average price, empty when none is missing or no price is known.</summary>
    public string Cost { get; init; } = "";

    /// <summary>Gets the quests that ask for it.</summary>
    public string Quests { get; init; } = "";
}
