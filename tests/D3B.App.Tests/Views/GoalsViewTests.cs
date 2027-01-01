using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Dofus;
using D3B.App.Views;
using D3B.Bot.Localization;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Achievements;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The goals' tab, as the window draws it (D810 to D813): a quest followed, its tree, the collections, what the goals share and the steps by hand.</summary>
public sealed class GoalsViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static void Shows(MainWindow window, MainViewModel main, GoalsTab tab)
    {
        var localizer = Localizer.Instance;

        foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
        {
            localizer.Use(language);
            main.Dofus.ShowTabCommand.Execute(tab);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<DofusView>().Single(page => page.IsEffectivelyVisible);

            Assert.Empty(Layouts.Cut(window, view, $"goals-{tab}-{localizer.Culture.TwoLetterISOLanguageName}"));
        }

        localizer.Use(Localizer.French);
        main.Refresh();
    }

    [Fact]
    public async Task AQuestFollowedHasItsSheetAndWhatTheBotLeavesSaysWhatToDo()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var (connection, bot) = await _play.EnterAsync(301);
        var runner = await TestHosts.RunningAsync(host);
        var book = host.Services.GetRequiredService<QuestBook>();
        var path = _directory.Combine("app.json");

        connection.Server(new QuestListEvent { Finished = { new FinishedQuest { QuestId = TestPlay.ZoneQuestId, Times = 1 } } });
        await bot.ProcessedAsync();
        book.Hands.Leave(new QuestHand(bot.Key, "Meneuse", TestPlay.ZoneQuestId, 0, GameText.Of(LocalizedText.Invariant("Stopped")), _play.Time.GetUtcNow()));
        book.Hands.Leave(new QuestHand(bot.Key, "Meneuse", TestPlay.SoulsQuestId, TestPlay.SoulsObjectiveId, GameText.Of(LocalizedText.Invariant("Stopped")), _play.Time.GetUtcNow()));

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(GoalsViewTests).Assembly).Dispatch(
            async () =>
            {
                var localizer = Localizer.Instance;

                localizer.Use(Localizer.French);

                var main = new MainViewModel(runner, localizer, preferences: AppPreferences.Load(path));
                var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

                main.Refresh();
                window.Show();
                main.ShowQuests();

                // From the quests' page, a row opens its sheet, which stays at the top of the goals.
                main.Quests.ShowTabCommand.Execute(D3B.App.ViewModels.Quests.QuestTab.Quests);
                main.Quests.Rows.Single(row => row.Id == TestPlay.NextQuestId).FollowCommand.Execute(null);

                var goals = main.Dofus;

                Assert.Equal(($"quest:{TestPlay.NextQuestId}", true), (goals.Selected!.Key, goals.Selected.IsFollowed));
                Assert.Equal(goals.Selected, goals.Rows[0]);
                Assert.Equal([0, 1], goals.Steps.Select(step => step.Depth));
                Assert.Equal([false, true], goals.Steps.Select(step => step.IsDone));

                goals.Steps[0].ToggleCommand.Execute(null);
                Assert.Single(goals.Steps);
                goals.IsTree = false;
                Assert.Equal([TestPlay.ZoneQuestId, TestPlay.NextQuestId], goals.Steps.SelectMany(step => step.Quests));
                goals.IsTree = true;

                main.Dofus.Follow(new DofusSource(0, 0, TestPlay.SoulsQuestId, 0));
                Assert.StartsWith("À faire : ", goals.Steps[^1].Hint, StringComparison.Ordinal);
                Assert.Equal([$"quest:{TestPlay.NextQuestId}", $"quest:{TestPlay.SoulsQuestId}"], AppPreferences.Load(path).Goals);

                main.Dofus.Follow(new DofusSource(0, 0, TestPlay.BlockedQuestId, 0));
                Assert.StartsWith("Après « ", goals.Steps[0].Hint, StringComparison.Ordinal);
                main.Dofus.Follow(new DofusSource(0, TestPlay.QuestAchievementId, 0, 0));
                Shows(window, main, GoalsTab.Sheets);

                Shows(window, main, GoalsTab.Collections);
                Assert.Equal(5, goals.Collections.Count);
                Assert.Equal("0 / 2", goals.Collections[0].Standing);

                Shows(window, main, GoalsTab.Common);
                Assert.Contains(goals.Crossings, crossing => crossing.Goals.Contains(", ", StringComparison.Ordinal));

                // What the server says is done is no longer waited for; what waits says what to do.
                Shows(window, main, GoalsTab.ByHand);
                Assert.Equal("À la main (1)", goals.HandsText);
                Assert.Equal([TestPlay.SoulsQuestId, TestPlay.ZoneQuestId], goals.Hands.Select(hand => hand.Hand.QuestId));
                Assert.True(goals.Hands[0].CanResume);
                Assert.NotEqual("", goals.Hands[0].Todo);

                goals.Hands[0].ResumeCommand.Execute(null);
                Assert.NotNull(bot.Activity);
                bot.Activity.Stop();
                await bot.Activity.Completion;
                main.Refresh();

                goals.Hands[0].DoneCommand.Execute(null);
                Assert.Equal("À la main", goals.HandsText);
                Assert.All(goals.Hands, hand => Assert.False(hand.IsOpen));

                goals.ShowTabCommand.Execute(GoalsTab.Sheets);
                goals.ToggleFollowCommand.Execute(null);
                Assert.DoesNotContain(goals.Rows, row => row.Key == $"achievement:{TestPlay.QuestAchievementId}");

                localizer.Use(Localizer.English);
                window.Close();

                return true;
            },
            TestContext.Current.CancellationToken);
    }
}
