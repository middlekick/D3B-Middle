using Avalonia.Media;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>A rune put on the item shown (D815).</summary>
/// <param name="Icon">The rune's icon, or <see langword="null"/> when the pack holds none.</param>
/// <param name="Name">Its name.</param>
/// <param name="Changes">The lines that changed, and how.</param>
/// <param name="When">When.</param>
/// <param name="Price">What it cost.</param>
/// <param name="HasPassed">Whether a line gained.</param>
internal sealed record RuneAttemptViewModel(IImage? Icon, string Name, string Changes, string When, string Price, bool HasPassed);
