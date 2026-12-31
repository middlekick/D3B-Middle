using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Events;
using D3B.App.Views;
using D3B.Bot.Fighting;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Storage.Events;
using D3B.Storage.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>A problem met by a character, from the home page to the notifications, as the window draws them (D759 to D763).</summary>
public sealed class EventsViewTests : IAsyncDisposable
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
    public async Task AProblemShowsOnTheHomePageWithItsReasonAndIsExplainedThenSettled()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var now = _play.Time.GetUtcNow();
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);
        var events = host.Services.GetRequiredService<EventBook>();

        connection.Server(new InventoryContentEvent { Kamas = 120 });
        await bot.ProcessedAsync();

        await using (var context = await host.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation))
        {
            context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Combats", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now, LastAt = now.AddMinutes(9), EndedAt = now.AddMinutes(9), Outcome = D3B.Bot.Activities.ActivityOutcome.Stopped, Kamas = 24_000, FightsWon = 90, FightsLost = 1 });
            await context.SaveChangesAsync(cancellation);
        }

        await host.Services.GetRequiredService<RunBook>().LoadAsync(cancellation);

        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(EventsViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            try
            {
                main.Refresh();
                main.ShowHome();
                window.Show();
                main.Refresh();

                Assert.False(main.Home.Events.HasToLookAt);
                Assert.True(main.Statistics.HasToday);
                Assert.Equal("24000", string.Concat(main.Statistics.Today[0].Value.Where(char.IsAsciiDigit)));

                // Started without the kamas its zaaps ask: the block is said, with its reason, and what to do.
                var character = main.Bots.Items.Single();
                var fights = character.Activities.First(choice => choice.Definition?.Id == FightingModule.ActivityId);

                character.Start(fights);

                for (var attempt = 0; attempt < 200 && events.Events.IsEmpty; attempt++)
                {
                    await Task.Delay(20, cancellation);
                    main.Refresh();
                }

                main.Refresh();

                var problem = Assert.Single(main.Home.Events.ToLookAt);

                Assert.Contains("120", problem.Reason, StringComparison.Ordinal);
                Assert.Equal(1, main.Events.Unread);
                Assert.Single(main.Toasts.Recent, toast => toast.Text.Contains("120", StringComparison.Ordinal));

                bot.Activity!.Stop();

                for (var attempt = 0; attempt < 200 && bot.Activity is { IsOver: false }; attempt++)
                    await Task.Delay(20, cancellation);

                // Again within the quarter of an hour: counted, not said.
                character.Refresh();
                character.Start(fights);

                for (var attempt = 0; attempt < 200 && events.Events[0].Count is 1; attempt++)
                {
                    await Task.Delay(20, cancellation);
                    main.Refresh();
                }

                Assert.Equal(2, Assert.Single(events.Events).Count);
                Assert.Single(main.Toasts.Recent, toast => toast.Text.Contains("120", StringComparison.Ordinal));
                bot.Activity!.Stop();

                for (var attempt = 0; attempt < 200 && bot.Activity is { IsOver: false }; attempt++)
                    await Task.Delay(20, cancellation);

                main.Home.Diagnosis.FoldCommand.Execute(null);

                foreach (var culture in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
                {
                    localizer.Use(culture);
                    main.ShowHome();
                    main.Refresh();
                    Assert.Empty(Layouts.Cut(window, Page<HomeView>(window), "home-events-" + culture.Name));

                    main.ShowEvents();

                    if (!main.Events.Rows[0].IsUnfolded)
                        main.Events.Rows[0].Understand.Execute(null);

                    main.Refresh();
                    Assert.Empty(Layouts.Cut(window, Page<EventsView>(window), "events-" + culture.Name));
                    Assert.True(main.Events.Rows[0].IsUnfolded);

                    main.ShowRelease();
                    main.Refresh();
                    Assert.Empty(Layouts.Cut(window, Page<ReleaseView>(window), "release-" + culture.Name));
                }

                Assert.Equal(0, main.Events.Unread);

                main.ShowEvents();
                main.Refresh();
                main.Events.Rows[0].Settle.Execute(null);
                main.Refresh();
                Assert.Empty(main.Home.Events.ToLookAt);
            }
            finally
            {
                window.Close();
                localizer.Use(Localizer.English);
            }

            // A value, so that the session awaits the whole of it.
            return true;
        }, cancellation);
    }

    [Fact]
    public async Task EveryEventHasItsSheetAndAnActivityCutIsResumedByHandAlone()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var (_, bot) = await _play.EnterAsync(301, TestPlay.MapId);
        var events = host.Services.GetRequiredService<EventBook>();
        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(EventsViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer) { IsSandbox = true };
            var window = new MainWindow { DataContext = main, Width = 960, Height = 600 };

            try
            {
                main.Refresh();
                window.Show();
                main.Refresh();

                var fights = main.Bots.Items.Single().Activities.First(choice => choice.Definition?.Id == FightingModule.ActivityId);
                var why = D3B.Bot.Activities.ActivityRun.CutShort;

                foreach (var kind in Enum.GetValues<EventKind>())
                    events.Note(new KeptEvent { Kind = kind, AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, Name = "Character", Activity = fights.Name, Reason = RunReason.Of(why), Doing = RunReason.Of(why), Tries = 2, IsFinal = kind is EventKind.Failed });

                foreach (var culture in new[] { Localizer.English, Localizer.Spanish, Localizer.French })
                {
                    localizer.Use(culture);
                    main.ShowEvents();

                    foreach (var one in events.Events.Reverse())
                    {
                        main.Refresh();

                        if (main.Events.Rows.Single(row => row.Id == one.Id) is { IsUnfolded: false } folded)
                            folded.Understand.Execute(null);

                        main.Refresh();

                        var facts = main.Events.Rows.Single(row => row.Id == one.Id).Facts;

                        // A text that is missing shows its name in brackets.
                        Assert.NotEmpty(facts);
                        Assert.DoesNotContain(facts, fact => fact.Label.StartsWith('[') || fact.Text.StartsWith('[') || fact.Text.Length is 0);
                        Assert.Equal(one.Kind switch { EventKind.Failed or EventKind.Full or EventKind.GivenUp => 5, _ => one.IsProblem || one.Kind is EventKind.Restarted ? 4 : 1 }, facts.Count);
                    }

                    Assert.Empty(Layouts.Cut(window, Page<EventsView>(window), "events-sheets-" + culture.Name));
                }

                // Nothing starts by itself: the button does.
                Assert.Null(bot.Activity);

                var cut = main.Events.Rows.Single(row => row.Id == events.Events.Single(one => one.Kind is EventKind.Cut).Id);

                Assert.Equal((true, "Reprendre"), (cut.CanReplay, cut.ReplayText));
                cut.Replay!.Execute(null);

                for (var attempt = 0; attempt < 200 && bot.Activity is null; attempt++)
                    await Task.Delay(20, cancellation);

                Assert.NotNull(bot.Activity);
                main.Refresh();
                Assert.DoesNotContain(main.Events.Rows, row => row.CanReplay);
                bot.Activity.Stop();
                await bot.Activity.Completion;
            }
            finally
            {
                window.Close();
                localizer.Use(Localizer.English);
            }

            return true;
        }, cancellation);
    }

    [Theory]
    [InlineData("NotUnloaded", "EventAdviceFull")]
    [InlineData("FailStillFullHarvest", "EventAdviceFull")]
    [InlineData("FailStuckInDialog", "EventAdviceStuck")]
    [InlineData("FailChestNotOpened", "EventAdviceStuck")]
    [InlineData("WayNeedsQuest", "EventAdviceNeeds")]
    [InlineData("WayNone", "EventAdviceWay")]
    [InlineData("FailNoKey", "EventAdviceDungeon")]
    [InlineData("FailZoneGone", "EventAdviceProfile")]
    [InlineData("Unexpected", "EventAdviceUnexpected")]
    [InlineData("SomethingNew", "EventAdviceFailed")]
    [InlineData(null, "EventAdviceFailed")]
    public void WhatToDoIsSaidByTheCauseAndInEveryLanguage(string? cause, string key)
    {
        var failed = new KeptEvent { Kind = EventKind.Failed, Reason = new RunReason(new Dictionary<string, string> { ["en"] = "Why" }, []) { Cause = cause } };

        Assert.Equal(key, EventAdvice.KeyOf(failed));
        Assert.All([Localizer.French, Localizer.English, Localizer.Spanish], culture => Assert.DoesNotContain('[', new Localizer(culture)[key]));
    }

    private static T Page<T>(Window window)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();

        return window.GetVisualDescendants().OfType<T>().Single(view => view.IsEffectivelyVisible);
    }
}
