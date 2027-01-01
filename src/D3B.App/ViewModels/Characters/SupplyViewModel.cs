namespace D3B.App.ViewModels.Characters;

/// <summary>What is left of something the activity uses up (D777).</summary>
/// <param name="Text">The item, how many are left and for how long.</param>
/// <param name="IsLow">Whether it is running out.</param>
internal sealed record SupplyViewModel(string Text, bool IsLow);
