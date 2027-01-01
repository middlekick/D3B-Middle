using System.Windows.Input;

namespace D3B.App.ViewModels.Planning;

/// <summary>A planning of the project.</summary>
/// <param name="Id">Its list's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Detail">How many steps it has.</param>
/// <param name="IsSelected">Whether it shows.</param>
/// <param name="SelectCommand">Shows it.</param>
internal sealed record PlanningRowViewModel(string Id, string Name, string Detail, bool IsSelected, ICommand SelectCommand);
