namespace D3B.App.ViewModels.Events;

/// <summary>A line of an event's sheet: what was wanted, tried, to do, and what it costs (D770).</summary>
/// <param name="Label">What the line is about.</param>
/// <param name="Text">What it says.</param>
internal sealed record EventFact(string Label, string Text);
