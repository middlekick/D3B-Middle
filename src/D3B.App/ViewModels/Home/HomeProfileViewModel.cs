using System.Windows.Input;
using D3B.App.Controls;

namespace D3B.App.ViewModels.Home;

/// <summary>A profile the home page offers: a favourite, or one of the last used (D762).</summary>
/// <param name="Id">The profile's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Look">Its activity's icon and colour.</param>
/// <param name="IsFavorite">Whether it has a star.</param>
/// <param name="Prepare">Prepares it below, to check it and start it.</param>
internal sealed record HomeProfileViewModel(string Id, string Name, Look Look, bool IsFavorite, ICommand Prepare);
