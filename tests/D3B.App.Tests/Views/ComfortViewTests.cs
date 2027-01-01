using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls.Tables;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.MyProfiles;
using D3B.App.ViewModels.Studio;
using D3B.App.Views;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Studio.Assets;

namespace D3B.App.Tests.Views;

/// <summary>Reading, sorting and finding again (D819, D820): every page at three sizes of text, the tables, the way back and the search.</summary>
public sealed class ComfortViewTests : IAsyncDisposable
{
    private static readonly string[] _backgrounds = ["PanelColor", "CardBackgroundColor", "RecessColor", "WindowBackgroundColor", "PaletteColor"];

    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static IEnumerable<(string Name, Action Show)> Pages(MainViewModel main)
    {
        yield return ("home", main.ShowHome);
        yield return ("profiles", main.ShowProfiles);
        yield return ("sequencer", main.ShowSequencer);
        yield return ("statistics", main.ShowStatistics);
        yield return ("wealth", main.ShowWealth);
        yield return ("events", main.ShowEvents);
        yield return ("release", main.ShowRelease);
        yield return ("quests", main.ShowQuests);
        yield return ("archmonsters", main.ShowArchmonsters);
        yield return ("dofus", main.ShowDofus);
        yield return ("breeding", main.ShowBreeding);
        yield return ("prices", main.ShowPrices);
        yield return ("teams", main.ShowTeams);
        yield return ("planning", main.ShowPlanning);
        yield return ("jobs", main.ShowJobs);
        yield return ("smithmagic", main.ShowSmithmagic);
        yield return ("world", main.ShowWorld);
        yield return ("settings", main.ShowSettings);
    }

    private async Task InAppAsync(Action<MainViewModel, MainWindow, string> check)
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);

        await _play.EnterAsync(301);

        var runner = await TestHosts.RunningAsync(host);
        var path = _directory.Combine("app.json");

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ComfortViewTests).Assembly).Dispatch(
            () =>
            {
                Localizer.Instance.Use(Localizer.French);

                var main = new MainViewModel(runner, Localizer.Instance, preferences: AppPreferences.Load(path));
                var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

                main.Refresh();
                window.Show();
                Dispatcher.UIThread.RunJobs();

                try
                {
                    check(main, window, path);
                }
                finally
                {
                    window.Close();
                    Localizer.Instance.Use(Localizer.English);
                }

                return true;
            },
            TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("fr", 1)]
    [InlineData("fr", 1.15)]
    [InlineData("fr", 1.3)]
    [InlineData("en", 1)]
    [InlineData("en", 1.15)]
    [InlineData("en", 1.3)]
    [InlineData("es", 1)]
    [InlineData("es", 1.15)]
    [InlineData("es", 1.3)]
    public async Task NoPageCutsAWordNorLeavesAControlNamelessAtAnySizeOfText(string language, double scale)
    {
        await InAppAsync((main, window, _) =>
        {
            Localizer.Instance.Use(language switch { "fr" => Localizer.French, "es" => Localizer.Spanish, _ => Localizer.English });
            main.Layout.UseScale(scale);

            var cut = new List<string>();

            foreach (var (name, show) in Pages(main))
            {
                // One tab at a time, as the many of a long session would fill the strip.
                main.Editor.CloseAll();
                show();
                main.Refresh();
                Dispatcher.UIThread.RunJobs();
                cut.AddRange(Layouts.Cut(window, window, $"comfort-{name}-{language}-{scale * 100}").Select(text => $"{name} {text}"));
            }

            Assert.Equal("", string.Join(Environment.NewLine, cut));
        });
    }

    [Fact]
    public async Task TheTextsGrowWithTheirMenusAndAreKept()
    {
        await InAppAsync((main, window, path) =>
        {
            main.ShowProfiles();
            main.Layout.UseScale(StudioLayout.LargestScale);
            main.Layout.UseTight(true);
            Dispatcher.UIThread.RunJobs();

            var page = window.GetVisualDescendants().OfType<MyProfilesView>().Single();

            Assert.Equal(1.3, page.TransformToVisual(window)!.Value.M11, 3);
            Assert.Equal((960 * 1.3, 600 * 1.3), (window.MinWidth, window.MinHeight));
            Assert.Contains("Tight", window.Classes);

            // A menu opens as large as the page: the platform's own popups, which this one has none of, follow what they open from.
            Assert.True(new Popup { Child = new Border() }.InheritsTransform);
            Assert.Equal(new DisplayChoice(1.3, true), AppPreferences.Load(path).Display);
        });
    }

    [Fact]
    public async Task BackShowsThePageBeforeAndF11GivesThePageTheScreen()
    {
        await InAppAsync((main, window, _) =>
        {
            main.ShowHome();
            main.ShowQuests();
            main.ShowPrices();
            window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
            Assert.True(main.IsQuestsShown);
            main.Editor.GoBackCommand.Execute(null);
            Assert.True(main.IsHomeShown);
            main.Editor.GoForwardCommand.Execute(null);
            Assert.True(main.IsQuestsShown);

            // Another page opened from there forgets what was ahead.
            main.ShowJobs();
            Assert.False(main.Editor.GoForwardCommand.CanExecute(null));

            window.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, WindowState.FullScreen), (main.Layout.IsFullPage, window.WindowState));
            Assert.False(window.GetVisualDescendants().OfType<DockPanel>().Single(panel => panel.Name is "ActivityBar").IsVisible);
            window.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, WindowState.Normal), (main.Layout.IsFullPage, window.WindowState));
        });
    }

    [Fact]
    public async Task ATableIsSortedByItsTitlesAndKeepsItsColumnsAndThePageItsFilters()
    {
        await InAppAsync((main, window, path) =>
        {
            main.ShowQuests();
            main.Quests.ShowTabCommand.Execute(D3B.App.ViewModels.Quests.QuestTab.Quests);
            Dispatcher.UIThread.RunJobs();

            var table = main.Quests.Columns;
            var title = window.GetVisualDescendants().OfType<TableHeader>().Single(header => header.IsEffectivelyVisible).GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("TableTitle"));
            var own = main.Quests.Rows.Select(row => row.Name).ToList();
            var named = own.Order(StringComparer.Create(Localizer.French, true)).ToList();

            title.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(named, main.Quests.Rows.Select(row => row.Name));
            title.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(named.AsEnumerable().Reverse(), main.Quests.Rows.Select(row => row.Name));
            title.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(own, main.Quests.Rows.Select(row => row.Name));

            var level = table.Columns.Single(column => column.Key is "Level");

            table.Resize(level, 90);
            table.Toggle(table.Columns.Single(column => column.Key is "Standing"));
            table.SortBy(level);
            Dispatcher.UIThread.RunJobs();

            // Titles and rows share the columns to the pixel.
            var rows = window.GetVisualDescendants().OfType<TableRow>().Where(row => row.IsEffectivelyVisible && row is not TableHeader).ToList();
            var header = window.GetVisualDescendants().OfType<TableHeader>().Single(header => header.IsEffectivelyVisible);

            Assert.All(rows, row => Assert.Equal(header.TranslatePoint(header.Children[1].Bounds.TopLeft, window)!.Value.X, row.TranslatePoint(row.Children.First(child => Grid.GetColumn(child) is 2).Bounds.TopLeft, window)!.Value.X, 1));

            main.Quests.OnlyOpen = true;
            main.Quests.Bands[2].SelectCommand.Execute(null);
            main.Prices.LeastLevel = 50;

            var again = new MainViewModel(new HostRunner(_ => throw new InvalidOperationException()), Localizer.Instance, preferences: AppPreferences.Load(path));

            Assert.Equal(("Level", false, 90.0), (again.Quests.Columns.Sort, again.Quests.Columns.IsDescending, again.Quests.Columns.WidthOf(level)));
            Assert.False(again.Quests.Columns.IsShown(table.Columns.Single(column => column.Key is "Standing")));
            Assert.Equal((true, 50m), (again.Quests.OnlyOpen, again.Prices.LeastLevel));

            Assert.True(again.Quests.Bands[2].IsSelected);

            // Back to its own value, a filter is no longer kept.
            main.Quests.OnlyOpen = false;
            Assert.DoesNotContain("Quests.OnlyOpen", AppPreferences.Load(path).Filters.Keys);
        });
    }

    [Fact]
    public async Task TheSearchFindsWhatTheGameHoldsAndOpensItsPage()
    {
        await InAppAsync((main, _, _) =>
        {
            main.ShowQuests();
            main.Quests.ShowTabCommand.Execute(D3B.App.ViewModels.Quests.QuestTab.Quests);

            var quest = main.Quests.Rows.Single(row => row.Id == TestPlay.NextQuestId).Name;

            main.Quests.HidesDone = true;
            main.ShowHome();
            main.Search.Open(SearchScope.Quests);
            Assert.Empty(main.Search.Groups);
            main.Search.Query = "EPEE POUR";
            main.Search.RunActive();
            Assert.Equal((true, quest, false), (main.IsQuestsShown, main.Quests.Query, main.Quests.HidesDone));
            Assert.Contains(main.Quests.Rows, row => row.Name == quest);

            main.ShowDofus();

            var dofus = main.Dofus.Rows.Single(row => row.Source.ItemId == TestPlay.DofusItemId);

            main.ShowHome();
            main.Search.Open(SearchScope.Dofus);
            main.Search.Query = dofus.Name;
            main.Search.RunActive();
            Assert.Equal(dofus.Key, main.Dofus.Selected!.Key);
        });
    }

    [Fact]
    public async Task TheProfilesShownGoInOneFileAndAnEarlierVersionComesBack()
    {
        var zip = _directory.Combine("given.d3b.zip");

        await InAppAsync((main, _, _) =>
        {
            var library = main.Profiles.Assets!;

            // What the page waits for is run by the thread that waits here.
            static void Done(Task task)
            {
                while (!task.IsCompleted)
                    Dispatcher.UIThread.RunJobs();

                task.GetAwaiter().GetResult();
            }

            void Save(string id, string name, string behavior)
            {
                Done(library.SaveAsync(new ProfileAsset { Id = id, Name = name, Behavior = behavior }, TestContext.Current.CancellationToken));
                main.Refresh();
                main.MyProfiles.Refresh(null);
            }

            MyProfileViewModel Card(string name)
            {
                return main.MyProfiles.Groups.SelectMany(group => group.Cards).Single(card => card.Name == name);
            }

            main.ShowProfiles();
            Save("p1", "Farm", "d3b.harvest");
            Save("p2", "Other", "d3b.harvest");
            Assert.False(Card("Farm").HasVersions);
            Save("p1", "Farm", "d3b.fight");
            Done(((IAsyncRelayCommand)Card("Farm").Versions.Single().Command).ExecuteAsync(null));
            Assert.Equal("d3b.harvest", library.Find<ProfileAsset>("p1")!.Behavior);

            // The search chooses what is given.
            main.Assets.PickExport = name => Task.FromResult<string?>(name.EndsWith(AssetLibrary.BundleExtension, StringComparison.Ordinal) ? zip : null);
            main.MyProfiles.Filter = "Far";
            Done(main.MyProfiles.ExportCommand.ExecuteAsync(null));

            using var bundle = ZipFile.OpenRead(zip);

            Assert.Equal(["Farm.profile.json"], bundle.Entries.Select(entry => entry.FullName));
        });
    }

    [Theory]
    [InlineData("DimColor")]
    [InlineData("MutedColor")]
    [InlineData("ForegroundColor")]
    [InlineData("ErrorTextColor")]
    [InlineData("WarningTextColor")]
    public async Task TheTextsStandOutOfWhatIsBehindThem(string key)
    {
        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ComfortViewTests).Assembly).Dispatch(
            () =>
            {
                static double Light(Color color)
                {
                    static double Linear(byte part)
                    {
                        return part / 255.0 is var share && share <= 0.03928 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
                    }

                    return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
                }

                foreach (var behind in _backgrounds)
                {
                    var text = (Color)Application.Current!.FindResource(key)!;
                    var back = (Color)Application.Current!.FindResource(behind)!;

                    // What the accessibility guidelines ask of a small text.
                    Assert.True((Light(text) + 0.05) / (Light(back) + 0.05) >= 4.5, $"{key} on {behind}");
                }

                return true;
            },
            TestContext.Current.CancellationToken);
    }
}
