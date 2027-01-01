namespace D3B.App.ViewModels.Statistics;

/// <summary>Two sessions side by side: what they brought, and the settings that differ (D783).</summary>
/// <param name="Left">The first session's name.</param>
/// <param name="Right">The second's.</param>
/// <param name="Rows">What they brought.</param>
/// <param name="Settings">The settings that differ.</param>
/// <param name="SettingsNote">What is to be known of the settings: none differs, or a session did not keep them.</param>
/// <param name="Warning">What keeps the comparison from telling much, empty when nothing does.</param>
internal sealed record SessionComparisonViewModel(string Left, string Right, IReadOnlyList<ComparisonRowViewModel> Rows, IReadOnlyList<ComparisonRowViewModel> Settings, string SettingsNote, string Warning);
