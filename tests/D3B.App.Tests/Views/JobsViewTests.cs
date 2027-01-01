using System.Collections.Frozen;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Jobs;
using D3B.App.Views;
using D3B.Bot.Crafting;
using D3B.Bot.Prices;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The professions' page, as the window draws it (D786 to D790).</summary>
public sealed class JobsViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static string Plain(string text)
    {
        return text.Replace('\u202F', ' ').Replace('\u00A0', ' ');
    }

    [Fact]
    public async Task AProfessionShowsItsWaysACraftItsTreeAndWhatIsReservedGoesToTheShoppingList()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var now = _play.Time.GetUtcNow();

        host.Services.GetRequiredService<PriceBook>().Learn(DateOnly.FromDateTime(now.UtcDateTime), new Dictionary<int, long> { [TestPlay.Ash] = 120, [TestPlay.Chestnut] = 100, [TestPlay.Amulet] = 1_000, [TestPlay.Bread] = 50, [TestPlay.VitalityRune] = 10 }.ToFrozenDictionary());

        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);

        connection.Server(new JobExperiencesEvent { Jobs = { new JobExperience { JobId = TestPlay.Lumberjack, Level = 9, Experience = 750, LevelFloor = 720, NextLevelFloor = 900 } } });
        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = new ObjectItem { Uid = 5, ItemId = TestPlay.Ash, Quantity = 2 }, Position = 63 }, new InventoryObject { Item = new ObjectItem { Uid = 6, ItemId = TestPlay.Bread, Quantity = 4 }, Position = 63 } } });
        await bot.ProcessedAsync();
        host.Services.GetRequiredService<CraftBook>().Note(new CraftMade(bot.Key, bot.State.ServerId, TestPlay.Amulet, 2, TestPlay.Lumberjack, 9, 2, now));

        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(JobsViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowJobs();

            var jobs = main.Jobs;
            var job = Assert.Single(jobs.Jobs);

            // 150 points to the next level: an ash gives 10 a harvest, an amulet was seen to give one.
            Assert.Equal(("Niv. 9", "150 XP restants"), (job.LevelText, Plain(job.Detail)));
            Assert.Contains(jobs.Ways, way => way is { IsSeen: true, Open: null } && way.Name.StartsWith("Récolter 15 ×", StringComparison.Ordinal) && way.Detail.Contains("jamais mesuré", StringComparison.Ordinal));
            Assert.Contains(jobs.Ways, way => way is { IsSeen: true, Open: not null } && way.Name.StartsWith("Fabriquer 150 ×", StringComparison.Ordinal) && Plain(way.Cost) == "54 000 kamas");
            jobs.Goal = 20;
            Assert.Equal("encore 3 050 XP", Plain(jobs.GoalText));
            Shows(JobsTab.Jobs);

            jobs.ShowTabCommand.Execute(JobsTab.Craft);
            jobs.Recipes.Single(row => row.ItemId == TestPlay.Amulet).SelectCommand.Execute(null);
            jobs.Amount = 2;

            // Six ashes, two held: four to pay, and the two held cost what they would sell for.
            var line = jobs.Tree[0];

            Assert.Equal(("6", "2", "4"), (line.Needed, line.Held, line.Lacking));
            Assert.Equal([CraftPace.Cheapest, CraftPace.Balanced, CraftPace.Fastest], jobs.Strategies.Select(strategy => strategy.Pace));
            Assert.Equal("480 kamas", Plain(jobs.Strategies[2].ToPay));
            Assert.Contains("720 kamas", Plain(jobs.Strategies[2].Cost), StringComparison.Ordinal);
            jobs.Strategies[2].ChooseCommand.Execute(null);

            // 240 of ashes sold as they are leave 235; two amulets 1,960 less the 480 to pay; the coefficient was never seen.
            Assert.Equal(["+235 kamas", "+1 480 kamas", "inconnu", "2 XP"], jobs.Outcomes.Select(outcome => Plain(outcome.Result)));
            Assert.Equal([false, true, false, false], jobs.Outcomes.Select(outcome => outcome.IsBest));
            Assert.Equal("720 kamas", Plain(Assert.Single(jobs.Past).Amount));
            Shows(JobsTab.Craft);

            jobs.MakeProfileCommand.Execute(null);
            Assert.StartsWith("Profil", jobs.Done, StringComparison.Ordinal);

            // The profile made opens: back to the page.
            main.ShowJobs();
            await jobs.ReserveCommand.ExecuteAsync(null);
            Assert.StartsWith("Réservé", jobs.Done, StringComparison.Ordinal);

            jobs.ShowTabCommand.Execute(JobsTab.Shopping);

            var house = Assert.Single(jobs.Shopping);

            Assert.Equal("480 kamas", Plain(house.Total));
            Assert.StartsWith("4 ×", Assert.Single(house.Rows).Name, StringComparison.Ordinal);
            Assert.Contains("4 ×", jobs.ShoppingText, StringComparison.Ordinal);
            Shows(JobsTab.Shopping);

            // The ashes are reserved: only the bread lies idle.
            jobs.ShowTabCommand.Execute(JobsTab.Idle);

            var idle = Assert.Single(jobs.Idle);

            Assert.Equal(("Vendre", "196 kamas"), (idle.Idea, Plain(idle.Amount)));
            Shows(JobsTab.Idle);
            window.Close();

            return true;

            void Shows(JobsTab tab)
            {
                foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
                {
                    localizer.Use(language);
                    main.Refresh();
                    Dispatcher.UIThread.RunJobs();

                    var view = window.GetVisualDescendants().OfType<JobsView>().Single(page => page.IsEffectivelyVisible);

                    Assert.Empty(Layouts.Cut(window, view, $"jobs-{tab}-{localizer.Culture.TwoLetterISOLanguageName}"));
                }

                localizer.Use(Localizer.French);
                main.Refresh();
            }
        }, cancellation);
    }
}
