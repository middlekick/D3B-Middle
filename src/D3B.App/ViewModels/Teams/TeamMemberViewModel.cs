using Avalonia.Media;
using D3B.App.Controls;

namespace D3B.App.ViewModels.Teams;

/// <summary>A member of a team before it leaves, and while it plays (D800, D801).</summary>
/// <param name="Id">The character's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Role">Whether it leads or follows, and its level.</param>
/// <param name="State">How it stands.</param>
/// <param name="Tone">That state's tone.</param>
/// <param name="Body">Its life, its bags and where it is; empty while it is away.</param>
/// <param name="Supplies">Its keys, stones and food, as the team's profile uses them.</param>
/// <param name="Problems">What should be settled before leaving.</param>
/// <param name="IsLeader">Whether it leads.</param>
/// <param name="Initials">Its portrait's letters.</param>
/// <param name="Color">Its portrait's color.</param>
/// <param name="Head">Its portrait, if known.</param>
internal sealed record TeamMemberViewModel(string Id, string Name, string Role, string State, Tone Tone, string Body, string Supplies, string Problems, bool IsLeader, string Initials, IBrush Color, IImage? Head);
