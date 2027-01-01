using System.Windows.Input;

namespace D3B.App.ViewModels.Jobs;

/// <summary>A way to a profession's next level (D786).</summary>
/// <param name="Name">What to gather or craft, and how many times.</param>
/// <param name="Detail">What each gives, and how long or what it sells for.</param>
/// <param name="Cost">What it costs.</param>
/// <param name="Trust">Whether the experience was seen or is reckoned.</param>
/// <param name="IsSeen">Whether it was seen.</param>
/// <param name="Open">Shows the craft, or <see langword="null"/> for a harvest.</param>
internal sealed record JobWayViewModel(string Name, string Detail, string Cost, string Trust, bool IsSeen, ICommand? Open);
