using System.Globalization;
using D3B.App.Localization;
using D3B.App.Updates;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Home;
using D3B.App.ViewModels.Releases;
using D3B.Data.Tests;
using D3B.Storage;

namespace D3B.App.Tests.ViewModels.Home;

/// <summary>What the home page tells of D3B itself, and what the version tells of itself (D761, D763).</summary>
public sealed class DiagnosisTests : IAsyncDisposable
{
    private readonly TestStore _store = new();

    public ValueTask DisposeAsync()
    {
        return _store.DisposeAsync();
    }

    [Fact]
    public void AnAppStartedWithoutItsLauncherNamesTheDataItLeftAside()
    {
        using var directory = new TemporaryDirectory();

        var app = directory.Combine("D3B Test 35");
        var data = Path.Combine(directory.Combine("D3B Test données"), "d3b.db");

        Directory.CreateDirectory(app);

        Assert.Null(DiagnosisViewModel.LaunchersDatabase(app, StorageSettings.DefaultPath));

        Directory.CreateDirectory(Path.GetDirectoryName(data)!);
        File.WriteAllText(data, "");

        // As the app's folder is written, with its separator at the end.
        Assert.Equal(data, DiagnosisViewModel.LaunchersDatabase(app + Path.DirectorySeparatorChar, StorageSettings.DefaultPath));
        Assert.Null(DiagnosisViewModel.LaunchersDatabase(app, data));
    }

    [Fact]
    public async Task TheHomePageSaysWhatIsLookedAtAndWhetherAllIsWell()
    {
        await _store.OpenedAsync();

        var main = new MainViewModel(await TestHosts.RunningAsync(_store.Host), new Localizer(Localizer.French));

        main.ShowHome();
        main.Refresh();

        var diagnosis = main.Home.Diagnosis;

        Assert.True(diagnosis.IsShown);
        Assert.Contains(diagnosis.Lines, line => line.Name == "Données" && !line.IsProblem);
        Assert.Contains(diagnosis.Lines, line => line.Name == "Version" && line.Text.Contains($"Test {ReleaseNotes.Current.Test}", StringComparison.Ordinal));
        Assert.Equal(diagnosis.IsWell, diagnosis.Lines.All(line => !line.IsProblem));
    }

    [Fact]
    public async Task TheVersionSaysInEachLanguageWhatOfAPageIsStillToBeConfirmed()
    {
        var notes = ReleaseNotes.Current;

        Assert.All([.. notes.News, .. notes.Known, .. notes.Trial, .. notes.Seen], note => Assert.True(note.En.Length > 0 && note.Fr.Length > 0 && note.Es.Length > 0 && note.In(CultureInfo.GetCultureInfo("fr")) == note.Fr));

        await _store.OpenedAsync();

        var main = new MainViewModel(await TestHosts.RunningAsync(_store.Host), new Localizer(Localizer.French));

        main.ShowHome();
        main.Refresh();
        Assert.False(main.HasTrial);

        main.ShowPrices();
        main.Refresh();
        Assert.Equal(notes.Trial.Single(note => note.Page is "prices").Fr, main.TrialText);

        // Every page named is one the editor opens.
        main.ShowQuests();
        main.ShowArchmonsters();
        main.ShowBreeding();
        main.ShowSmithmagic();
        main.ShowWealth();
        Assert.Empty(notes.Trial.Select(note => note.Page).Where(page => page is not null).Except(main.Editor.Items.Select(tab => tab.Key)));

        main.ShowRelease();
        Assert.IsType<ReleaseViewModel>(main.Editor.Selected?.Content);
        Assert.EndsWith($"Test {notes.Test}", main.Editor.Selected!.Title, StringComparison.Ordinal);
    }
}
