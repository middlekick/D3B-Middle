using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Quests;
using D3B.App.Views;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The quests' tab as the window draws it (D647).</summary>
public sealed class QuestsViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    [Fact]
    public async Task EachListShowsItsZonesItsRowsAndWhatIsFinishedInFrench()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);

        var (connection, bot) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        connection.Server(new QuestListEvent { Finished = { new FinishedQuest { QuestId = TestPlay.ZoneQuestId, Times = 1 } } });
        await bot.ProcessedAsync();

        var runner = await TestHosts.RunningAsync(host);
        var texts = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(QuestsViewTests).Assembly).Dispatch(() =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 1000 };
            var shown = new Dictionary<QuestTab, List<string>>();

            main.Refresh();
            window.Show();
            main.ShowQuests();

            foreach (var tab in Enum.GetValues<QuestTab>())
            {
                main.Quests.ShowTabCommand.Execute(tab);
                main.Quests.Rows.FirstOrDefault(row => row.CanOpen)?.ToggleCommand.Execute(null);
                main.Quests.PickAllCommand.Execute(null);
                main.Refresh();
                Dispatcher.UIThread.RunJobs();

                var view = window.GetVisualDescendants().OfType<QuestsView>().Single(view => view.IsEffectivelyVisible);

                shown[tab] = [.. view.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).OfType<string>().Where(text => text.Length > 0)];
                Drawings.Draw(window, "quests-" + tab.ToString().ToLowerInvariant() + "-fr");
            }

            localizer.Use(Localizer.English);
            window.Close();

            return shown;
        }, TestContext.Current.CancellationToken);

        Assert.All(texts, shown => Assert.Contains(shown.Key is QuestTab.Wanted ? "Tous les panneaux" : "Toutes les zones", shown.Value));
        Assert.Contains("terminé", texts[QuestTab.Quests]);
        Assert.Contains("besoin de ton aide", texts[QuestTab.Quests]);
        Assert.Contains("1 / 2 quêtes", texts[QuestTab.QuestAchievements]);
        Assert.Contains("1 coché", texts[QuestTab.Monsters]);
        Assert.All(texts.Values.SelectMany(shown => shown), text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
    }

    [Fact]
    public async Task AStepLearntIsReadForgottenPutBackAndShownAgainFromItsList()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);

        await _play.EnterAsync(301, TestPlay.InsideMapId);

        var quests = _play.Tables.Quests;
        var quest = quests.Quests.ToArray().First(quest => quest.Id == TestPlay.ZoneQuestId);
        var objective = quests.ObjectivesOf(quest)[0].Id;
        var book = host.Services.GetRequiredService<QuestBook>();
        var lesson = new QuestLesson(objective, TestPlay.MapId, 1, 0, [4, 5]) { Acts = [new QuestAct(TestPlay.MapId, 0, 12, 0, []), new QuestAct(TestPlay.MapId, 1, 0, 0, [4, 5])] };

        book.Learn(lesson);

        var runner = await TestHosts.RunningAsync(host);

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(QuestsViewTests).Assembly).Dispatch(() =>
        {
            var localizer = Localizer.Instance;
            var main = new MainViewModel(runner, localizer);
            var view = new QuestLessonsView();
            var window = new Window { Content = view, Width = 380, Height = 420 };

            try
            {
                main.Refresh();
                window.DataContext = main.Quests.Lessons;
                window.Show();

                foreach (var culture in new[] { Localizer.English, Localizer.Spanish, Localizer.French })
                {
                    localizer.Use(culture);
                    main.ShowQuests();
                    Dispatcher.UIThread.RunJobs();
                    Drawings.Draw(window, "quest-lessons-" + culture.Name);

                    var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? "").ToList();

                    Assert.True(texts.Count >= 5);
                    Assert.DoesNotContain(texts, text => text.StartsWith('['));
                    Assert.Equal(2, Assert.Single(main.Quests.Lessons.Rows).Acts.Split(Environment.NewLine).Length);
                }

                var row = main.Quests.Lessons.Rows[0];

                row.ForgetCommand.Execute(null);
                main.Refresh();
                Assert.Empty(book.Lessons);

                // Still in the list, to be put back.
                Assert.Same(row, Assert.Single(main.Quests.Lessons.Rows));
                row.PutBackCommand.Execute(null);
                main.Refresh();
                Assert.Equal([lesson], book.Lessons);

                main.Quests.Lessons.Rows[0].ShowAgainCommand.Execute(null);
                main.Refresh();
                Assert.Empty(book.Lessons);
                Assert.NotNull(book.ShownSince(TestPlay.ZoneQuestId));

                main.ShowQuests();
                Assert.True(main.Quests.Lessons.IsEmpty);
            }
            finally
            {
                window.Close();
                localizer.Use(Localizer.English);
            }

            return true;
        }, TestContext.Current.CancellationToken);
    }
}
