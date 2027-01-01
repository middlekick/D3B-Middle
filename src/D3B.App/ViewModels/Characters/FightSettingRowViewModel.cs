using D3B.App.ViewModels.Teams;

namespace D3B.App.ViewModels.Characters;

/// <summary>One setting of a character's fights: what it follows, and who said so (D805).</summary>
/// <param name="Name">The setting.</param>
/// <param name="Value">What its next fight follows.</param>
/// <param name="Origin">Where the value comes from: the settings, the character or its profile.</param>
/// <param name="IsOwn">Whether the character sets it itself.</param>
/// <param name="Choices">What it may be set to, none for what a profile alone sets.</param>
internal sealed record FightSettingRowViewModel(string Name, string Value, string Origin, bool IsOwn, IReadOnlyList<TeamPickViewModel> Choices)
{
    /// <summary>Gets a value indicating whether the character may set it.</summary>
    public bool CanChoose => Choices.Count > 0;
}
