namespace D3B.App.ViewModels.Breeding;

/// <summary>Something to do in the breeding, and when (D724).</summary>
/// <param name="Text">What.</param>
/// <param name="Detail">With which mounts, or how.</param>
/// <param name="When">When, in words.</param>
/// <param name="IsNow">Whether it can be done now.</param>
internal sealed record BreedingTaskViewModel(string Text, string Detail, string When, bool IsNow);
