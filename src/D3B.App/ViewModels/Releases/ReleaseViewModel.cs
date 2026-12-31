using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Localization;
using D3B.App.Updates;

namespace D3B.App.ViewModels.Releases;

/// <summary>The page « This version »: what it brings, what it misses, and what is still to be confirmed in game (D763).</summary>
internal sealed partial class ReleaseViewModel : ObservableObject
{
    private readonly ReleaseNotes _notes;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the page's title.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>Gets the lists, each under its name.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ReleaseGroupViewModel> Groups { get; private set; } = [];

    /// <summary>Initializes a new instance of the <see cref="ReleaseViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="notes">What the version says of itself.</param>
    public ReleaseViewModel(Localizer localizer, ReleaseNotes notes)
    {
        Localizer = localizer;
        _notes = notes;
        Refresh();
    }

    /// <summary>Says it again, in the language chosen.</summary>
    public void Refresh()
    {
        var title = Localizer.Format("ReleaseTitle", _notes.Test);

        if (title == Title && Groups is [var first, ..] && first.Name == Localizer["ReleaseNews"])
            return;

        Title = title;
        Groups =
        [
            GroupOf("ReleaseNews", _notes.News),
            GroupOf("ReleaseTrial", _notes.Trial),
            GroupOf("ReleaseKnown", _notes.Known),
            GroupOf("ReleaseSeen", _notes.Seen),
        ];
    }

    /// <summary>Tells what of a page is still to be confirmed in game.</summary>
    /// <param name="page">The page's key.</param>
    /// <returns>It, or an empty text.</returns>
    public string TrialOf(string? page)
    {
        return string.Join("\n", _notes.Trial.Where(note => page is not null && note.Page == page).Select(note => note.In(Localizer.Culture)));
    }

    private ReleaseGroupViewModel GroupOf(string key, IReadOnlyList<ReleaseNote> notes)
    {
        return new ReleaseGroupViewModel(Localizer[key], [.. notes.Select(note => note.In(Localizer.Culture))]);
    }
}
