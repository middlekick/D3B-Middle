using Avalonia.Headless;
using Avalonia.Threading;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Settings;
using D3B.App.Views;
using D3B.Bot.Fighting;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Storage.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The home page's launcher and a profile's own start, as the window draws and starts them (D675, D676).</summary>
public sealed class HomeLauncherViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _game.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task AnActivityIsChosenCheckedAndStartedAndAProfileStartsFromItsPage()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var now = _play.Time.GetUtcNow();
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);

        connection.Server(new InventoryContentEvent { Kamas = 120 });
        await bot.ProcessedAsync();

        await using (var context = await host.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation))
        {
            var reason = RunReason.Of(D3B.Bot.Activities.ActivityRun.CutShort);

            context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Larves", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now.AddHours(-9), LastAt = now.AddHours(-7), EndedAt = now.AddHours(-7), Outcome = D3B.Bot.Activities.ActivityOutcome.Stopped, Kamas = 24_000, FightsWon = 90, FightsLost = 1, Reasons = [reason] });
            await context.SaveChangesAsync(cancellation);
        }

        await host.Services.GetRequiredService<RunBook>().LoadAsync(cancellation);

        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(HomeLauncherViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 1000 };
            var launcher = main.Home.Launcher;

            // Closed whatever happens: a window left open hides what failed.
            try
            {
                main.Refresh();
                main.ShowHome();
                window.Show();
                main.Refresh();

                // The last session says how long, how many fights and why it ended.
                var last = Assert.Single(main.Statistics.Latest);

                Assert.Contains("90", last.Figures, StringComparison.Ordinal);
                Assert.True(last.HasReason);

                var fights = launcher.Activities.Single(activity => activity.ActivityId == FightingModule.ActivityId);

                fights.ChooseCommand.Execute(null);

                Assert.True(launcher.IsOpen && launcher.CanStart);
                Assert.StartsWith("Lancer sur ", launcher.StartText, StringComparison.Ordinal);

                // The check is made off the window's thread, and shown at the refresh that finds it done.
                for (var attempt = 0; attempt < 200 && launcher.Notes.Count is 0; attempt++)
                {
                    await Task.Delay(20, cancellation);
                    main.Refresh();
                }

                Assert.Contains(launcher.Notes, note => note.IsProblem && note.Text.Contains("120", StringComparison.Ordinal));
                Dispatcher.UIThread.RunJobs();
                Drawings.Draw(window, "home-launcher-fr");

                launcher.StartCommand.Execute(null);
                main.Refresh();

                Assert.Equal(FightingModule.ActivityId, main.Bots.Items.Single().SelectedActivity?.Definition?.Id);
                Assert.True(bot.Activity is { IsOver: false });
                Assert.False(launcher.CanStart);

                bot.Activity!.Stop();

                for (var attempt = 0; attempt < 200 && bot.Activity is { IsOver: false }; attempt++)
                    await Task.Delay(20, cancellation);

                main.Refresh();

                // A new profile opens on the few settings that matter, and starts from its own page once they hold.
                launcher.NewCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var profile = Assert.IsType<ProfileViewModel>(main.Editor.Selected?.Content);

                main.Refresh();
                Dispatcher.UIThread.RunJobs();
                Drawings.Draw(window, "profile-simple-fr");
                Assert.True(profile.Editor!.HasMore && !profile.Editor.ShowsMore);
                Assert.InRange(profile.Editor.Sections.SelectMany(section => section.InView).Count(field => field.IsVisible), 1, 7);
                Assert.True(profile.CanStart);
                ((FlagFieldViewModel)profile.Editor.FieldOf(nameof(FightSettings.IgnoreSummons))!).Value = true;
                await profile.StartCommand.ExecuteAsync(null);

                Assert.False(profile.IsNew || profile.IsDirty);
                Assert.Equal(profile.Id, main.Bots.Items.Single().SelectedActivity?.Profile?.Id);
                Assert.True(bot.Activity is { IsOver: false });

                bot.Activity!.Stop();
            }
            finally
            {
                localizer.Use(Localizer.English);
                window.Close();
            }

            // A value, so that the session awaits the whole of it.
            return true;
        }, cancellation);
    }
}
