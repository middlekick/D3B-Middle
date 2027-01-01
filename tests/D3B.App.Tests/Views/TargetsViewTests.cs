using System.Collections.Frozen;
using System.Collections.Immutable;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Dofus;
using D3B.App.ViewModels.Home;
using D3B.App.ViewModels.Targets;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Storage.Runs;
using D3B.Studio.Behaviors;
using D3B.Studio.Targets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.Views;

/// <summary>The results asked for, as the window draws them (D824, D825): made, reached, impossible, stopped, and never above their budget.</summary>
public sealed class TargetsViewTests : IAsyncDisposable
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

    private static void Ask(TargetsViewModel targets, TargetKind kind, decimal wanted)
    {
        targets.MakeCommand.Execute(null);
        targets.Kind = targets.Kinds.Single(each => each.Key == $"{kind}");

        if (targets.IsItemKind)
        {
            targets.ItemQuery = "frene";
            targets.Matches[0].ChooseCommand.Execute(null);
        }

        targets.Wanted = wanted;
        Assert.True(targets.CreateCommand.CanExecute(null));
        Done(targets.CreateCommand.ExecuteAsync(null));
    }

    private static void Shows(MainWindow window, MainViewModel main, string name)
    {
        foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
        {
            Localizer.Instance.Use(language);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<DofusView>().Single(page => page.IsEffectivelyVisible);

            Assert.Empty(Layouts.Cut(window, view, $"targets-{name}-{Localizer.Instance.Culture.TwoLetterISOLanguageName}"));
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

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(TargetsViewTests).Assembly).Dispatch(
            () =>
            {
                Localizer.Instance.Use(Localizer.French);

                var main = new MainViewModel(runner, Localizer.Instance, preferences: AppPreferences.Load(_directory.Combine("app.json")));
                var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

                main.Refresh();
                window.Show();
                main.ShowDofus();
                main.Dofus.ShowTabCommand.Execute(GoalsTab.Targets);
                main.Refresh();
                test(host, window, main, connection);
                window.Close();

                return true;
            },
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AStockIsAskedForSaysItsWaysAndIsReachedOnceInTheBank()
    {
        await PlayAsync(
            (host, window, main, connection) =>
            {
                var targets = main.Dofus.Targets;
                var bot = Assert.Single(main.Bots.Items).Bot;
                var guard = host.Services.GetRequiredService<StockGuard>();

                Assert.True(targets.IsEmpty);
                Shows(window, main, "none");
                targets.MakeCommand.Execute(null);
                targets.ItemQuery = "fre";
                Shows(window, main, "form");
                targets.CancelCommand.Execute(null);
                Ask(targets, TargetKind.Stock, 500);

                Assert.Equal("Garder 500 × Frêne en banque", targets.Selected!.Name);
                Assert.Equal("400 / 500", targets.Selected.Standing);
                Assert.Equal(TargetWay.Harvest, targets.Selected.Choice.Target.Way);
                Assert.Equal(["Conseillé · la moins chère · la plus rapide", "Autre façon", "Autre façon"], targets.Offers.Select(offer => offer.Rank));
                Assert.Equal("rien à faire à la main", targets.Offers[0].Hand);
                Assert.Contains("un calcul, jamais mesuré", targets.Offers[0].Time, StringComparison.Ordinal);
                Assert.Equal(2, targets.Steps.Count);
                Assert.True(targets.StartCommand.CanExecute(null));
                Assert.Equal(500, Assert.Single(guard.Rules).Quantity);
                Shows(window, main, "sheet");

                // Kept for the next start of the app, and the amount protected with it.
                Assert.Equal(targets.Selected.Choice, Assert.Single(AppPreferences.Load(_directory.Combine("app.json")).Targets));

                host.Services.GetRequiredService<BankLedger>().Seen(bot.Key.AccountId, bot.State.ServerId, new OpenStorage(0) { Stacks = ImmutableSortedDictionary<int, StorageItem>.Empty.Add(1, new StorageItem(1, TestPlay.Ash, 500)) }, _play.Time.GetUtcNow());
                main.Refresh();
                Assert.True(targets.Selected.IsReached);
                Assert.False(targets.StartCommand.CanExecute(null));
                Assert.Empty(targets.Steps);

                Done(targets.RemoveCommand.ExecuteAsync(null));
                Assert.True(targets.IsEmpty);
                Assert.Empty(guard.Rules);
            },
            (host, bot) =>
            {
                host.Services.GetRequiredService<PriceBook>().Learn(DateOnly.FromDateTime(_play.Time.GetUtcNow().UtcDateTime), new Dictionary<int, long> { [TestPlay.Ash] = 120, [TestPlay.Chestnut] = 100 }.ToFrozenDictionary());
                host.Services.GetRequiredService<BankLedger>().Remember(bot.Key.AccountId, new Dictionary<int, long> { [TestPlay.Ash] = 400 }, _play.Time.GetUtcNow());

                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task BuyingWaitsForAnAmountAndTheGeneralLimitsAndIsPlayedOnceOnly()
    {
        await PlayAsync(
            (host, window, main, _) =>
            {
                var targets = main.Dofus.Targets;
                var gate = host.Services.GetRequiredService<SpendingGate>();

                Ask(targets, TargetKind.Item, 100);
                targets.Offers[^1].ChooseCommand.Execute(null);

                Assert.Equal("environ 7 200 kamas aux derniers prix", Plain(targets.Offers[^1].Cost));
                Assert.True(targets.IsBuying);
                Assert.False(targets.StartCommand.CanExecute(null));
                Assert.Equal("Acheter demande un montant plus bas et tes limites générales.", targets.Block);

                targets.Budget = 5_000;
                main.Refresh();
                Assert.False(targets.StartCommand.CanExecute(null));

                (gate.PerDay, gate.PerSession) = (50_000, 50_000);
                main.Refresh();
                Assert.True(targets.StartCommand.CanExecute(null));
                Assert.Equal(5_000, Assert.Single(AppPreferences.Load(_directory.Combine("app.json")).Targets).Target.Budget);
                Shows(window, main, "buying");

                // Played again until the amount is there, a purchase would have its whole budget again each time.
                var steps = BehaviorSequences.Read(TargetSteps.Of(targets.Selected!.Choice.Target, "Ash", 60, host.Services.GetRequiredService<ActivityCatalog>()))!;
                var purchase = Assert.Single(steps.Steps);

                Assert.Equal(("buy", RepeatKind.Once), (purchase.Node, purchase.Repeat.Kind));
                Assert.Equal((5_000, true), ((int)purchase.Values["Budget"]!, (bool)purchase.Values["AllowPurchases"]!));
            },
            (host, bot) =>
            {
                host.Services.GetRequiredService<PriceBook>().Learn(DateOnly.FromDateTime(_play.Time.GetUtcNow().UtcDateTime), new Dictionary<int, long> { [TestPlay.Ash] = 120 }.ToFrozenDictionary());

                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task AResultNothingBringsSaysWhyAndOneStoppedSaysWhatStoppedItAndIsTakenUpAgain()
    {
        await PlayAsync(
            (_, window, main, _) =>
            {
                var targets = main.Dofus.Targets;

                Ask(targets, TargetKind.Kamas, 9_000);
                Assert.Equal("1 000 / 9 000", Plain(targets.Selected!.Standing));
                Assert.StartsWith("Aucun de tes profils", targets.Block, StringComparison.Ordinal);
                Assert.False(targets.StartCommand.CanExecute(null));
                Shows(window, main, "impossible");

                Ask(targets, TargetKind.Job, 20);
                Assert.Equal("Reprendre", targets.StartText);
                Assert.Contains("avant la fin. Plus rien à récolter.", targets.Block, StringComparison.Ordinal);
                Assert.True(targets.StartCommand.CanExecute(null));
                Shows(window, main, "stopped");

                targets.StartCommand.Execute(null);
                main.Refresh();
                Assert.True(targets.IsRunning, main.Bots.Items[0].Error);
                Assert.Equal("Bûcheron : atteindre le niveau 20", main.Bots.Items[0].Bot.Activity!.Title);
                Assert.Equal("", targets.Block);

                // What was expected stays as the sessions add up, those before it aside.
                Assert.Equal(["Prévu : Récolter avec ton métier : Bûcheron, durée inconnue, 0 kamas", "Réel : rien de mesuré pour l’instant"], targets.Plan.Select(Plain));
                Shows(window, main, "running");
                targets.StopCommand.Execute(null);
            },
            async (host, _) =>
            {
                var now = _play.Time.GetUtcNow();
                var cancellation = TestContext.Current.CancellationToken;

                await using (var context = await host.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation))
                {
                    context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Bûcheron : atteindre le niveau 20", Activity = "Harvest", StartedAt = now.AddHours(-9), LastAt = now.AddHours(-8), EndedAt = now.AddHours(-8), Outcome = ActivityOutcome.Failed, Reasons = [RunReason.Of(GameText.Of(LocalizedText.Invariant("Une raison plus ancienne.")))] });
                    context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Bûcheron : atteindre le niveau 20", Activity = "Harvest", StartedAt = now.AddHours(-2), LastAt = now.AddHours(-1), EndedAt = now.AddHours(-1), Outcome = ActivityOutcome.Failed, Reasons = [RunReason.Of(GameText.Of(LocalizedText.Invariant("Plus rien à récolter.")))] });
                    await context.SaveChangesAsync(cancellation);
                }

                await host.Services.GetRequiredService<RunBook>().LoadAsync(cancellation);
            });
    }

    [Fact]
    public async Task AResultIsSharedEquallyWithAnotherAccountOfTheServerAndEachCountsItsOwn()
    {
        await PlayAsync(
            (host, window, main, _) =>
            {
                var targets = main.Dofus.Targets;
                var preferences = _directory.Combine("app.json");

                targets.MakeCommand.Execute(null);
                targets.Kind = targets.Kinds.Single(each => each.Key == $"{TargetKind.Stock}");
                Assert.True(targets.CanShare);
                Assert.Single(targets.Sharers).IsIn = true;
                Shows(window, main, "sharing");
                Ask(targets, TargetKind.Stock, 501);

                var parts = AppPreferences.Load(preferences).Targets;

                Assert.Equal([251, 250], parts.Select(part => part.Target.Amount));
                Assert.Equal(2, parts.Select(part => part.Character).Distinct().Count());
                Assert.NotNull(parts[0].Group);
                Assert.Equal(parts[0].Group, parts[1].Group);
                Assert.Equal("Ensemble : 251 / 501", targets.Parts[0]);
                Assert.Equal(3, targets.Parts.Count);

                // One rule for both, and a surplus makes up for nobody: four hundred in a bank is a part done, no more.
                Assert.Equal(501, Assert.Single(host.Services.GetRequiredService<StockGuard>().Rules).Quantity);
                Assert.True(targets.Selected!.IsReached);
                Shows(window, main, "shared");

                // The day's list tells the part that is left, and a line ticked comes back tomorrow only.
                main.ShowHome();
                main.Refresh();

                var daily = main.Home.Daily;

                Assert.InRange(daily.Lines.Count, 2, 5);
                Assert.Contains(daily.Lines, line => line.Kind is DailyKind.Targets && line.Text.Contains("250", StringComparison.Ordinal));
                Assert.DoesNotContain(daily.Lines, line => line.Kind is DailyKind.Mounts or DailyKind.Sales);
                window.Width = 960;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(Layouts.Cut(window, window.GetVisualDescendants().OfType<HomeView>().Single(page => page.IsEffectivelyVisible), "home-daily"));

                daily.Lines.Single(line => line.Kind is DailyKind.Almanax).Done.Execute(null);
                main.Refresh();
                Assert.DoesNotContain(daily.Lines, line => line.Kind is DailyKind.Almanax);
                Assert.Equal(DateOnly.FromDateTime(_play.Time.GetLocalNow().Date), AppPreferences.Load(preferences).Ticked[nameof(DailyKind.Almanax)]);
                _play.Time.Advance(TimeSpan.FromDays(1));
                main.Refresh();
                Assert.Contains(daily.Lines, line => line.Kind is DailyKind.Almanax);

                daily.Lines.Single(line => line.Kind is DailyKind.Targets).Open.Execute(null);
                Assert.True(main.Dofus.IsTargets);
            },
            async (host, bot) =>
            {
                await _play.EnterAsync(300, TestPlay.MapId, TestPlay.Account with { Id = TestPlay.AccountId + 1 }, TestPlay.CharacterId + 1, "Other");
                host.Services.GetRequiredService<BankLedger>().Remember(bot.Key.AccountId, new Dictionary<int, long> { [TestPlay.Ash] = 400 }, _play.Time.GetUtcNow());
            });
    }
}
