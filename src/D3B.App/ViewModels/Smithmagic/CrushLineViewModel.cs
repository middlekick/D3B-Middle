namespace D3B.App.ViewModels.Smithmagic;

/// <summary>An item crushed before, said (D718).</summary>
/// <param name="Percent">Its coefficient, and how it moved since the time before.</param>
/// <param name="When">When.</param>
/// <param name="Runes">What its runes were worth.</param>
/// <param name="Gain">What it brought.</param>
/// <param name="IsUp">Whether it paid.</param>
/// <param name="IsDown">Whether it lost.</param>
internal sealed record CrushLineViewModel(string Percent, string When, string Runes, string Gain, bool IsUp, bool IsDown);
