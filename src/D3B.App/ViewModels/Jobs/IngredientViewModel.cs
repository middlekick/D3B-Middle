using Avalonia;

namespace D3B.App.ViewModels.Jobs;

/// <summary>A line of a craft's tree (D787).</summary>
/// <param name="Depth">How deep it is under the item.</param>
/// <param name="Name">The ingredient.</param>
/// <param name="Needed">How many it takes.</param>
/// <param name="Held">How many are held.</param>
/// <param name="Lacking">How many lack.</param>
/// <param name="Way">Where those come from.</param>
/// <param name="Cost">What they cost.</param>
/// <param name="IsLacking">Whether some lack.</param>
internal sealed record IngredientViewModel(int Depth, string Name, string Needed, string Held, string Lacking, string Way, string Cost, bool IsLacking)
{
    private const int Step = 18;

    /// <summary>Gets the line's shift.</summary>
    public Thickness Indent => new(Step * Depth, 0, 0, 0);
}
