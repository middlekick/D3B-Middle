using System.Windows.Input;
using D3B.App.Controls;

namespace D3B.App.ViewModels.MyProfiles;

/// <summary>A profile's card: what it plays, what it brought, and what to do with it (D688).</summary>
internal sealed record MyProfileViewModel
{
    /// <summary>Gets the profile, whose own commands the card's menu uses.</summary>
    public required ProfileViewModel Profile { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its activity.</summary>
    public required string Activity { get; init; }

    /// <summary>Gets its folder, when the page groups by activity.</summary>
    public string Folder { get; init; } = "";

    /// <summary>Gets its activity's icon and colour (D696).</summary>
    public required Look Look { get; init; }

    /// <summary>Gets what its sessions brought an hour, empty before any.</summary>
    public string Rate { get; init; } = "";

    /// <summary>Gets how many sessions it played and when the last one was.</summary>
    public string Played { get; init; } = "";

    /// <summary>Gets who plays it now, empty when nobody does.</summary>
    public string Running { get; init; } = "";

    /// <summary>Gets why it is to be looked at, empty when it holds.</summary>
    public string Review { get; init; } = "";

    /// <summary>Gets the folders it may go to.</summary>
    public IReadOnlyList<MyProfileFolderViewModel> Folders { get; init; } = [];

    /// <summary>Gets whether it is marked with a star (D762).</summary>
    public bool IsFavorite { get; init; }

    /// <summary>Gets what gives it a star, or takes it back.</summary>
    public required ICommand Star { get; init; }

    /// <summary>Gets what starts it on the character chosen.</summary>
    public required ICommand Start { get; init; }

    /// <summary>Gets what stops it.</summary>
    public required ICommand Stop { get; init; }

    /// <summary>Gets what opens its settings.</summary>
    public required ICommand Open { get; init; }

    /// <summary>Gets whether a character plays it.</summary>
    public bool IsRunning => Running.Length > 0;

    /// <summary>Gets whether it is to be looked at.</summary>
    public bool NeedsReview => Review.Length > 0;

    /// <summary>Gets whether its sessions say what it brings.</summary>
    public bool HasRate => Rate.Length > 0;

    /// <summary>Gets whether its folder is worth saying.</summary>
    public bool HasFolder => Folder.Length > 0;

    /// <summary>Gets whether it may go to another folder.</summary>
    public bool HasFolders => Folders.Count > 0;

    /// <summary>Gets what the profile was before each saving, by its date, and what gives it back (D821).</summary>
    public IReadOnlyList<MyProfileFolderViewModel> Versions { get; init; } = [];

    /// <summary>Gets whether it was saved more than once.</summary>
    public bool HasVersions => Versions.Count > 0;

    /// <summary>Gets whether it was given with D3B, to copy rather than to change.</summary>
    public bool IsGiven => Profile.IsGiven;
}
