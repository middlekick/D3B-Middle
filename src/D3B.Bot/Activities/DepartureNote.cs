using D3B.Bot.Localization;

namespace D3B.Bot.Activities;

/// <summary>Something looked at before an activity starts, such as the kamas for the zaaps (D674).</summary>
/// <param name="IsProblem">Whether it will hold the activity up; else it is in order.</param>
/// <param name="Text">What to say of it, with what to do for a problem.</param>
public readonly record struct DepartureNote(bool IsProblem, GameText Text);
