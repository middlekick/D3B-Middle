namespace D3B.App.ViewModels.Smithmagic;

/// <summary>The last coefficient known for an item (D718).</summary>
/// <param name="Percent">The coefficient, or <see langword="null"/> when none is known, or none young enough to be counted on (D818): it is never guessed.</param>
/// <param name="Text">The coefficient, said.</param>
/// <param name="Detail">How old it is, and whether others gave it.</param>
internal sealed record CrushKnown(double? Percent, string Text, string Detail)
{
    /// <summary>Gets whether it is known.</summary>
    public bool IsKnown => Percent is not null;
}
