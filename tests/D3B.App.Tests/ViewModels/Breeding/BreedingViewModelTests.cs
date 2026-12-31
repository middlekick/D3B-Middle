using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Breeding;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.ViewModels.Breeding;

/// <summary>The breeding's tab (D724): the mount wanted, its parents, what to do next and the runs it makes.</summary>
public sealed class BreedingViewModelTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();
    private readonly Localizer _localizer = new(Localizer.English);
    private IHost? _host;

    // The glyphs of the test's pack are drawn, which needs the platform.
    private static Task<bool> OnTheUIThreadAsync(Func<Task> body)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(BreedingViewModelTests).Assembly).Dispatch(
            async () =>
            {
                await body();

                return true;
            },
            TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _host?.Dispose();
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private async Task<MainViewModel> OpenedAsync(Localizer localizer)
    {
        _host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        await _play.EnterAsync(301);

        var main = new MainViewModel(await TestHosts.RunningAsync(_host), localizer);

        main.Refresh();
        main.ShowBreeding();

        return main;
    }

    private static OwnedMount Owned(string id, int itemId, bool isMale)
    {
        return new OwnedMount(id, itemId, 1, isMale, false, false, 20_000, 20_000, 20_000, 0, Stable.Place);
    }

    [Fact]
    public Task TheMountWantedShowsItsParentsAndWhatToDoNext()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var main = await OpenedAsync(_localizer);
            var page = main.Breeding;

            // The first that is bred, the wild ones being caught.
            Assert.Equal(TestPlay.BredMount, page.Selected!.Mount.ItemId);
            Assert.Equal(3, page.Steps.Count);
            Assert.Equal("No mount read yet: open your bank, your stable and your paddocks.", page.OwnedText);
            Assert.Equal("Open the stable and each paddock once", page.Tasks[0].Text);
            Assert.True(page.Tasks[0].IsNow);
            Assert.True(page.CaptureCommand.CanExecute(null));

            var mounts = new[] { Owned("a", TestPlay.WildMount, isMale: true), Owned("b", TestPlay.OtherWildMount, isMale: false) }.ToImmutableDictionary(mount => mount.Id);

            _host!.Services.GetRequiredService<BreedingBook>().Note(TestPlay.AccountId, 0, stable => stable with { At = DateTimeOffset.UtcNow, Mounts = mounts });
            page.Chance = 100;
            main.Refresh();

            Assert.StartsWith("Mate two mounts", page.Tasks[0].Text, StringComparison.Ordinal);
            Assert.Equal("×1", page.Rows.Single(row => row.Mount.ItemId == TestPlay.WildMount).Owned);
            Assert.False(page.NeedsCaptures);

            page.Rows.Single(row => row.Mount.ItemId == TestPlay.LastMount).SelectCommand.Execute(null);

            Assert.True(page.NeedsCaptures);
            Assert.Equal(TestPlay.LastMount, page.Selected.Mount.ItemId);
        });
    }

    [Fact]
    public Task CatchingMakesAProfileThatStopsWithoutANet()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var main = await OpenedAsync(_localizer);

            main.Breeding.CaptureCommand.Execute(null);

            var written = Assert.IsType<ProfileViewModel>(main.Profiles.Editing).Editor!.Write()!.Replace(" ", "", StringComparison.Ordinal);

            Assert.Contains("\"captureMounts\":true", written, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"captureMuldos\":false", written, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"stopWithoutNet\":true", written, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public Task TheTabIsDrawnInFrenchWithNoTextLeftOut()
    {
        return OnTheUIThreadAsync(async () =>
        {
            Localizer.Instance.Use(Localizer.French);

            var main = await OpenedAsync(Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            window.Show();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<BreedingView>().Single(view => view.IsEffectivelyVisible);
            var texts = view.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).OfType<string>().Where(text => text.Length > 0).ToList();

            Localizer.Instance.Use(Localizer.English);
            window.Close();

            Assert.Contains("Ce qu’il faut faire", texts);
            Assert.Contains("Ouvre une fois l’étable et chaque enclos", texts);
            Assert.All(texts, text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
        });
    }
}
