using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Archmonsters;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.ViewModels.Archmonsters;

/// <summary>The archmonsters' tab (D714): what is held and missing, the filters, where one was seen, and the runs its buttons start.</summary>
public sealed class ArchmonstersViewModelTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnArchmonster();
    private readonly Localizer _localizer = new(Localizer.English);
    private IHost? _host;

    // The glyphs of the test's pack are drawn, which needs the platform.
    private static Task<bool> OnTheUIThreadAsync(Func<Task> body)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ArchmonstersViewModelTests).Assembly).Dispatch(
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

    private async Task<(MainViewModel Main, TestConnection Connection, BotActor Bot)> OpenedAsync()
    {
        _host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);

        var (connection, bot) = await _play.EnterAsync(301);
        var main = new MainViewModel(await TestHosts.RunningAsync(_host), _localizer);

        main.Refresh();
        main.ShowArchmonsters();

        return (main, connection, bot);
    }

    [Fact]
    public Task EachSoulSaysWhereTheCharacterIsWithIt()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, connection, bot) = await OpenedAsync();
            var page = main.Archmonsters;
            var row = Assert.Single(page.Rows);

            Assert.Equal((TestPlay.ArchmonsterId, "missing", "Step 2"), (row.Target.MonsterId, row.StandingText, row.StageText));
            Assert.Equal("1 missing · 0 held · 0 given", page.CountText);
            Assert.Contains("bank was not read", page.Unread, StringComparison.Ordinal);

            connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 51, ItemId = TestPlay.SoulItemId, Quantity = 2 }, Position = InventoryItem.NotWorn } });
            await bot.ProcessedAsync();
            _host!.Services.GetRequiredService<ArchmonsterSightings>().Note(new ArchmonsterSighting(TestPlay.ArchmonsterId, TestPlay.MapId, DateTimeOffset.UtcNow, 12, 1));
            main.Refresh();

            Assert.Equal((SoulStanding.Held, "held × 2"), (row.Standing, row.StandingText));
            Assert.Contains("[4,-18]", row.SeenText, StringComparison.Ordinal);

            page.OnlyMissing = true;
            Assert.True(page.IsEmpty);

            page.ShowGuardiansCommand.Execute(true);
            Assert.Equal(TestPlay.MuldoId, Assert.Single(page.Rows).Target.MonsterId);

            page.Query = "nothing named so";
            Assert.True(page.IsEmpty);
        });
    }

    [Fact]
    public Task TheButtonsStartARunForWhatTheySay()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, _, bot) = await OpenedAsync();
            var page = main.Archmonsters;

            Assert.False(page.PlayPickedCommand.CanExecute(null));
            Assert.Single(page.Rows).PickCommand.Execute(null);
            Assert.True(page.PlayPickedCommand.CanExecute(null));
            page.PlayAllCommand.Execute(null);

            Assert.Null(page.Character!.Error);

            var run = bot.Activity!;

            await TestWalks.AdvanceUntilAsync(_play.Time, () => run.Activity.Played is OcreActivity);
            Assert.False(page.PlayPickedCommand.CanExecute(null));

            run.Stop();
            await run.Completion;
        });
    }

    [Fact]
    public Task TheTabIsDrawnInFrenchWithNoTextLeftOut()
    {
        return OnTheUIThreadAsync(async () =>
        {
            Localizer.Instance.Use(Localizer.French);
            _host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
            await _play.EnterAsync(301);

            var main = new MainViewModel(await TestHosts.RunningAsync(_host), Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowArchmonsters();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<ArchmonstersView>().Single(view => view.IsEffectivelyVisible);
            var texts = view.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).OfType<string>().Where(text => text.Length > 0).ToList();

            Localizer.Instance.Use(Localizer.English);
            window.Close();

            Assert.Contains("Tout ce qui manque pour l’Ocre", texts);
            Assert.Contains("manquant", texts);
            Assert.All(texts, text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
        });
    }
}
