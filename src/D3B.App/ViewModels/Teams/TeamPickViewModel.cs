using System.Windows.Input;

namespace D3B.App.ViewModels.Teams;

/// <summary>Something to pick on the teams' page: a team, a character, a profile or a rule.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Detail">What it is, if it needs a word.</param>
/// <param name="IsOn">Whether it is the one chosen.</param>
/// <param name="Command">Picks it.</param>
internal sealed record TeamPickViewModel(string Name, string Detail, bool IsOn, ICommand Command);
