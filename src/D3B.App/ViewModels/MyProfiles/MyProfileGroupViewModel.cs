using System.Windows.Input;
using D3B.App.Controls;

namespace D3B.App.ViewModels.MyProfiles;

/// <summary>The profiles of an activity, or of a folder (D688).</summary>
/// <param name="Name">The activity or the folder.</param>
/// <param name="Look">The activity's icon and colour, or a folder's (D696).</param>
/// <param name="Cards">Its profiles, the last played first.</param>
/// <param name="Remove">Removes the folder, once empty; <see langword="null"/> otherwise.</param>
internal sealed record MyProfileGroupViewModel(string Name, Look Look, IReadOnlyList<MyProfileViewModel> Cards, ICommand? Remove = null)
{
    /// <summary>Gets how many profiles it holds.</summary>
    public int Count => Cards.Count;

    /// <summary>Gets whether it is a folder with nothing in it.</summary>
    public bool IsEmpty => Cards.Count is 0;
}
