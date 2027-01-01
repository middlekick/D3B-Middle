using System.Windows.Input;

namespace D3B.App.ViewModels.Routes;

/// <summary>A route the one open can be compared with.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Command">Compares them.</param>
internal sealed record RouteRivalViewModel(string Name, ICommand Command);
