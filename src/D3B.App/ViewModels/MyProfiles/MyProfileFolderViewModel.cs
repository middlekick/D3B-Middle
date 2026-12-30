using System.Windows.Input;

namespace D3B.App.ViewModels.MyProfiles;

/// <summary>A folder a profile may go to, a row of its card's menu (D688).</summary>
/// <param name="Name">The folder, or what the project's root is called.</param>
/// <param name="Command">Moves the profile there.</param>
internal sealed record MyProfileFolderViewModel(string Name, ICommand Command);
