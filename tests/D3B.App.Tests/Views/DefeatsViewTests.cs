using System.Collections.Immutable;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Engine.Tactics;
using D3B.Protocol.Game;
using D3B.Storage.Accounts;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The defeats' page and a character's fight settings, as the window draws them (D803 to D806).</summary>
public sealed class DefeatsViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static void Shows<TView>(MainWindow window, MainViewModel main, string name)
        where TView : Avalonia.Controls.Control
    {
        var localizer = Localizer.Instance;

        foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
        {
            localizer.Use(language);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<TView>().Single(page => page.IsEffectivelyVisible);

            Assert.Empty(Layouts.Cut(window, view, $"{name}-{localizer.Culture.TwoLetterISOLanguageName}"));
        }

        localizer.Use(Localizer.French);
        main.Refresh();
    }

    [Fact]
    public async Task ADefeatTellsItsFactsApartFromWhatMayExplainItAndTwoBotsOfOneFightTellItOnce()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var (_, bot) = await _play.EnterAsync(300, TestPlay.MapId);
        var now = _play.Time.GetUtcNow();
        var self = bot.Key.CharacterId;
        var lost = new FightReport(Guid.NewGuid(), bot.Key, 1, now, FightOutcome.Lost)
        {
            FightId = 3,
            MapId = TestPlay.NorthMapId,
            DungeonId = TestPlay.DungeonId,
            Rounds = 7,
            Lasted = TimeSpan.FromSeconds(252),
            IsPlayed = true,
            LifeAtStart = 2_400,
            MaxLifeAtStart = 4_000,
            Allies = [new FightReportAlly(self, null, 3_600) { DiedOn = 7, KilledBy = TestPlay.LarvaId }],
            Foes = [new FightReportFoe(TestPlay.LarvaId, true, 900, 2_000), new FightReportFoe(TestPlay.ArchmonsterId, false, 0, 1_500)],
            Losses = [new FightReportLoss(5, TestPlay.ArchmonsterId, self, 300), new FightReportLoss(6, TestPlay.LarvaId, self, 2_100)],
            Waiting = ImmutableSortedDictionary<int, int>.Empty.Add(12_737, 2),
        };
        var won = lost with { Id = Guid.NewGuid(), FightId = 4, Outcome = FightOutcome.Won, Rounds = 4, At = now.AddMinutes(-30), Losses = [new FightReportLoss(2, TestPlay.LarvaId, self, 600)] };
        var runner = await TestHosts.RunningAsync(host);
        var reports = host.Services.GetRequiredService<FightReports>();

        reports.Note(lost);
        reports.Note(lost with { Id = Guid.NewGuid(), Character = new(8, 80_001), At = now.AddSeconds(2) });
        reports.Note(won);

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(DefeatsViewTests).Assembly).Dispatch(() =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowStatistics();
            main.Statistics.ShowAllCommand.Execute(null);
            main.Statistics.ShowDefeatsCommand.Execute(null);
            main.Refresh();

            var defeats = main.Statistics.Defeats;

            // One fight, told by the two bots that fought it.
            Assert.Single(defeats.Rows);
            defeats.ShowDungeonsCommand.Execute(null);
            Assert.Equal([true, false], defeats.Rows.Select(row => row.IsLost));
            Assert.Empty(defeats.Rows[1].Guesses);

            // The character's own, chosen as on the other pages.
            defeats.Show(bot.Key, DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

            var facts = defeats.Rows[0].Facts.Select(fact => fact.Replace('\u202f', ' ').Replace('\u00a0', ' ')).ToList();

            Assert.Contains("perdu au tour 7 · 4:12", defeats.Rows[0].When, StringComparison.Ordinal);
            Assert.Contains("Parti avec 2 400 PV sur 4 000.", facts);
            Assert.Contains("2 400 dégâts reçus, dont 2 100 au tour 6.", facts);
            Assert.Contains(facts, fact => fact.Contains(": mort au tour 7, dernier coup de ", StringComparison.Ordinal));
            Assert.Contains(facts, fact => fact.StartsWith("Ennemis encore debout : 1 sur 2 (", StringComparison.Ordinal) && fact.Contains("900/2 000", StringComparison.Ordinal));
            Assert.Contains(facts, fact => fact.StartsWith("Sorts pas encore revenus", StringComparison.Ordinal) && fact.EndsWith("(2).", StringComparison.Ordinal));
            Assert.Contains("Combats gagnés dans cette salle : 1, au tour 4 en moyenne, avec 600 dégâts reçus.", facts);
            Assert.Equal(3, defeats.Rows[0].Guesses.Count);
            Shows<StatisticsView>(window, main, "defeats");
            window.Close();

            return true;
        }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AFightSettingIsInheritedThenTheCharactersOwnThenItsProfilesAndSaysWhoseItIs()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var (_, bot) = await _play.EnterAsync(300, TestPlay.MapId);
        var library = host.Services.GetRequiredService<AssetLibrary>();
        var fights = host.Services.GetRequiredService<ActivityCatalog>().All.Single(activity => activity.Id == FightingModule.ActivityId);
        var given = library.Find<BehaviorAsset>(GivenAssets.BehaviorOf(fights.Id))!;
        var profile = await library.SaveAsync(new ProfileAsset { Id = AssetLibrary.NewId(), Name = "Farm du soir", Behavior = given.Id, Values = ProfileForms.ValuesOf(given, fights.Settings.Write(new FightSettings { Placement = PlacementChoice.FurthestFromEnemies, Challenges = ChallengePlay.Hard })) }, cancellation);
        var runner = await TestHosts.RunningAsync(host);
        var preferences = AppPreferences.Load(_directory.Combine("app.json"));
        var bots = host.Services.GetRequiredService<Bots>();
        var accounts = host.Services.GetRequiredService<AccountBook>();

        await accounts.SeeAsync(TestPlay.Account, [new ListedCharacter(bot.Key.CharacterId, "Meneuse", 200)], _play.Time.GetUtcNow(), cancellation);

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(DefeatsViewTests).Assembly).Dispatch(async () =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer, preferences: preferences);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.OpenCharacter(bot.Key);
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var tab = window.GetVisualDescendants().OfType<CharacterView>().Single(view => view.IsEffectivelyVisible);
            var settings = ((D3B.App.ViewModels.Characters.CharacterTabViewModel)tab.DataContext!).Fights!;

            Assert.Equal(("Jugé", "Vient des Paramètres", false), (settings.Rows[0].Value, settings.Rows[0].Origin, settings.Rows[0].IsOwn));

            // The settings change: a character that sets nothing follows.
            bots.Conduct = new FightConduct { Placement = PlacementRule.NearestEnemies };
            main.Refresh();
            Assert.Equal("Au plus près", settings.Rows[0].Value);

            settings.Rows[0].Choices[3].Command.Execute(null);
            Assert.Equal(("Au plus loin", "Propre à ce personnage", true), (settings.Rows[0].Value, settings.Rows[0].Origin, settings.Rows[0].IsOwn));
            settings.Rows[2].Choices[1].Command.Execute(null);
            Assert.Equal(new FightConduct { Placement = PlacementRule.FurthestFromEnemies, AllowsSpectators = true }, bots.ConductOf(bot.Key));

            // Kept for the app's next start, for this character alone.
            var kept = FightChoice.Read(new ConfigurationBuilder().AddInMemoryCollection(AppPreferences.Load(preferences.Path).Host).Build());

            Assert.Equal((bot.Key, PlacementRule.FurthestFromEnemies, true), (Assert.Single(kept).Key, kept[bot.Key].Placement, kept[bot.Key].AllowsSpectators));
            Shows<CharacterView>(window, main, "fight-settings");

            settings.Rows[0].Choices[0].Command.Execute(null);
            Assert.Equal(("Au plus près", "Vient des Paramètres"), (settings.Rows[0].Value, settings.Rows[0].Origin));

            // A profile goes before both, and alone sets the challenges.
            await accounts.AssignAsync(bot.Key, profile.Id, cancellation);
            main.Refresh();
            Assert.Equal(("Au plus loin", "Vient du profil « Farm du soir »", false), (settings.Rows[0].Value, settings.Rows[0].Origin, settings.Rows[0].IsOwn));
            Assert.Equal(("Challenges", "Difficiles", false), (settings.Rows[^1].Name, settings.Rows[^1].Value, settings.Rows[^1].CanChoose));
            Shows<CharacterView>(window, main, "fight-settings-profile");
            window.Close();

            return true;
        }, cancellation);
    }
}
