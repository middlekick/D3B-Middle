namespace D3B.App.ViewModels.Targets;

/// <summary>A characteristic two equipments give (D830).</summary>
/// <param name="Name">The characteristic.</param>
/// <param name="Mine">What the set shown gives.</param>
/// <param name="Other">What the one it is compared with gives.</param>
/// <param name="Gap">The difference, signed.</param>
/// <param name="IsMore">Whether the set shown gives more.</param>
/// <param name="IsLess">Whether it gives less.</param>
internal sealed record SetLineViewModel(string Name, string Mine, string Other, string Gap, bool IsMore, bool IsLess);
