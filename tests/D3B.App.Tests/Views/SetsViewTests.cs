using System.Collections.Immutable;
using System.Text.Json.Nodes;
using System.Collections.Frozen;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Dofus;
using D3B.App.ViewModels.Targets;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Studio.Behaviors;
using D3B.Studio.Targets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.Views;

/// <summary>The results asked for together, as the window draws them (D829, D830): had, out of reach, too dear, started in one go, and compared.</summary>
public sealed class SetsViewTests : IAsyncDisposable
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

    private static void Done(Task task)
    {
        while (!task.IsCompleted)
            Dispatcher.UIThread.RunJobs();

        task.GetAwaiter().GetResult();
    }

    private static void Carries(TestConnection connection, int ash, long kamas = 0)
    {
        connection.Server(new InventoryContentEvent { Kamas = kamas, Objects = { new InventoryObject { Item = new ObjectItem { Uid = 5, ItemId = TestPlay.Ash, Quantity = ash }, Position = 63 } } });
    }

    private static void Shows(MainWindow window, MainViewModel main, string name)
    {
        foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
        {
            Localizer.Instance.Use(language);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<DofusView>().Single(page => page.IsEffectivelyVisible);

            Assert.Empty(Layouts.Cut(window, view, $"sets-{name}-{Localizer.Instance.Culture.TwoLetterISOLanguageName}"));
        }

        Localizer.Instance.Use(Localizer.French);
        main.Refresh();
    }

    private async Task PlayAsync(Action<IHost, MainWindow, MainViewModel, TestConnection> test, Func<IHost, BotActor, Task>? prepare = null)
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);

        connection.Server(new JobExperiencesEvent { Jobs = { new JobExperience { JobId = TestPlay.Lumberjack, Level = 9, Experience = 750, LevelFloor = 720, NextLevelFloor = 900 } } });
        Carries(connection, 40, 1_000);
        await bot.ProcessedAsync();

        if (prepare is not null)
            await prepare(host, bot);

        var runner = await TestHosts.RunningAsync(host);

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SetsViewTests).Assembly).Dispatch(
            () =>
            {
                Localizer.Instance.Use(Localizer.French);

                var main = new MainViewModel(runner, Localizer.Instance, preferences: AppPreferences.Load(_directory.Combine("app.json")));
                var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

                main.Refresh();
                window.Show();
                main.ShowDofus();
                main.Dofus.ShowTabCommand.Execute(GoalsTab.Sets);
                main.Refresh();
                test(host, window, main, connection);
                window.Close();

                return true;
            },
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ASetSaysWhatIsHadWhatIsTooDearAndStartsTheRestInOneGo()
    {
        await PlayAsync(
            (host, window, main, connection) =>
            {
                var sets = main.Dofus.Sets;
                var preferences = _directory.Combine("app.json");

                Assert.True(sets.IsEmpty);
                Shows(window, main, "none");
                sets.MakeCommand.Execute(null);
                (sets.NewName, sets.NewText) = ("Grand départ", "40 x Frêne\n#2478\n#10967\nBûcheron 20\nÉpée perdue");

                Assert.Equal("4 lignes comprises", sets.Understood);
                Assert.Equal(["Épée perdue"], sets.Unknown);
                Shows(window, main, "form");
                sets.CreateCommand.Execute(null);

                // The ash is in the bags, the amulet is made of it, a thing nothing gives has a price the budget does not reach, and the profession is played for nothing.
                Assert.Equal([SetStepState.Done, SetStepState.Ready, SetStepState.TooDear, SetStepState.Ready], sets.Steps.Select(step => step.State));
                Assert.Equal("1 / 4", sets.Selected!.Standing);
                Assert.Equal("Encore 3 à obtenir · environ 9 000 kamas aux derniers prix", Plain(sets.Left));
                Assert.StartsWith("Des lignes coûtent plus", sets.Block, StringComparison.Ordinal);
                Assert.True(sets.StartCommand.CanExecute(null));
                Assert.Equal(4, Assert.Single(AppPreferences.Load(preferences).Sets).Steps.Count);

                // The middle of each range against nothing worn.
                Assert.Equal(["+50", "-8", "+1"], sets.Lines.Select(line => line.Gap));
                Shows(window, main, "sheet");

                // The budget alone is not enough: the general limits stay above it.
                sets.Budget = 20_000;
                Assert.Equal(SetStepState.TooDear, sets.Steps[2].State);
                (host.Services.GetRequiredService<SpendingGate>().PerDay, host.Services.GetRequiredService<SpendingGate>().PerSession) = (50_000, 50_000);
                main.Refresh();
                Assert.Equal([SetStepState.Done, SetStepState.Ready, SetStepState.Ready, SetStepState.Ready], sets.Steps.Select(step => step.State));
                Assert.Equal("", sets.Block);

                sets.EditCommand.Execute(null);
                Assert.Equal("40 x Frêne\n#2478\n#10967\nBûcheron 20", sets.NewText);
                sets.NewText = "40 x Frêne";
                sets.CreateCommand.Execute(null);
                Assert.True(sets.Selected.IsReached);
                Assert.Equal("Plus rien à obtenir", sets.Left);
                Assert.Equal(20_000, sets.Selected.Choice.Budget);
                Assert.False(sets.StartCommand.CanExecute(null));
                Assert.False(sets.HasLines);

                // What is lost is asked for again, and its own sheet opens from its line.
                Carries(connection, 10, 1_000);
                Done(main.Bots.Items[0].Bot.ProcessedAsync());
                main.Refresh();
                Assert.Equal("10 / 40", Assert.Single(sets.Steps).Standing);
                sets.Steps[0].Open.Execute(null);
                Assert.True(main.Dofus.IsTargets);
                Assert.Equal((TestPlay.Ash, 40), (main.Dofus.Targets.Selected!.Choice.Target.ThingId, main.Dofus.Targets.Selected.Choice.Target.Amount));

                main.Dofus.ShowTabCommand.Execute(GoalsTab.Sets);
                main.Refresh();
                sets.StartCommand.Execute(null);
                main.Refresh();
                Assert.True(sets.IsRunning, main.Bots.Items[0].Error);
                Assert.Equal("Grand départ", main.Bots.Items[0].Bot.Activity!.Title);
                sets.StopCommand.Execute(null);

                // One after the other, each with its own budget and its own end; what is had already has no step.
                var played = BehaviorSequences.Read(TargetSteps.Of(
                    "set",
                    "Set",
                    [(new Target("a", TargetKind.Item, TestPlay.Ash, 50) { Way = TargetWay.Buy, Budget = 6_000 }, 20), (new Target("b", TargetKind.Stock, TestPlay.Chestnut, 10) { Way = TargetWay.Harvest }, 5), (new Target("c", TargetKind.Item, TestPlay.Ash, 1), 0)],
                    host.Services.GetRequiredService<ActivityCatalog>()))!;

                Assert.Equal([("buy", RepeatKind.Once), ("harvest", RepeatKind.Until), (TargetSteps.Bank, RepeatKind.Once)], played.Steps.Select(step => (step.Node, step.Repeat.Kind)));
                Assert.Equal(6_000, (int)played.Steps[0].Values["Budget"]!);
                sets.RemoveCommand.Execute(null);
                Assert.True(sets.IsEmpty);
            },
            (host, bot) =>
            {
                host.Services.GetRequiredService<PriceBook>().Learn(DateOnly.FromDateTime(_play.Time.GetUtcNow().UtcDateTime), new Dictionary<int, long> { [TestPlay.Ash] = 120, [TestPlay.Weightless] = 9_000 }.ToFrozenDictionary());

                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task EveryKindOfResultByEveryWayMakesStepsThatHold()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var activities = host.Services.GetRequiredService<ActivityCatalog>();
        var nodes = host.Services.GetRequiredService<NodeCatalog>();
        Target[] targets =
        [
            .. new[] { TargetWay.Harvest, TargetWay.Fight, TargetWay.Craft, TargetWay.Buy }.SelectMany(way => new[] { TargetKind.Stock, TargetKind.Item }.Select(kind => new Target("a", kind, TestPlay.Ash, 500) { Way = way, Budget = 1_000 })),
            new Target("a", TargetKind.Job, TestPlay.Lumberjack, 20) { Way = TargetWay.Harvest },
            new Target("a", TargetKind.Level, 0, 200) { Way = TargetWay.Fight },
        ];

        Assert.All(targets, target => Assert.Empty(BehaviorCompiler.Compile(TargetSteps.Of(target, "A", 60, activities), ImmutableSortedDictionary<string, JsonNode?>.Empty, nodes, null).Problems));
    }
}
