using D3B.Bot.Groups;

namespace D3B.App.Hosting;

/// <summary>A team the owner named: who leads, who follows and what it plays (D799).</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Leader">The leader's id, as <c>CharacterKey.ToId</c> gives it; <see langword="null"/> while nobody is in it.</param>
/// <param name="Followers">The followers' ids, in order.</param>
/// <param name="Profile">The id of the profile its leader plays, if one is chosen.</param>
/// <param name="Absence">What it does without one of its members.</param>
internal sealed record TeamChoice(string Id, string Name, string? Leader, IReadOnlyList<string> Followers, string? Profile = null, AbsenceRule Absence = AbsenceRule.Wait);
