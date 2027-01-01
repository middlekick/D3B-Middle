using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Groups;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Storage.Runs;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The teams' page, as the window draws it (D799 to D802).</summary>
public sealed class TeamsViewTests : IAsyncDisposable
{
    private const long OtherId = 80_001;

    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static RunRecord Run(long character, string name, DateTimeOffset from, int minutes, long kamas)
    {
        return new RunRecord { AccountId = character, CharacterId = character, CharacterName = name, LeaderId = 1, ServerId = 1, Title = "Combats", Activity = "Fights", StartedAt = from, LastAt = from.AddMinutes(minutes), EndedAt = from.AddMinutes(minutes), Outcome = ActivityOutcome.Stopped, Kamas = kamas, FightsWon = 90, Experience = 4_000_000 };
    }

    [Fact]
    public async Task ATeamLeavesWholeSaysWhoHoldsItBackAndStopsTogether()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var library = host.Services.GetRequiredService<AssetLibrary>();
        var wait = new NodeCall("wait", ImmutableSortedDictionary<string, JsonNode?>.Empty.Add("Seconds", 3_600));
        var behavior = await library.SaveAsync(BehaviorSequences.Write(new BehaviorAsset { Id = AssetLibrary.NewId(), Name = "Farm du soir" }, new BehaviorSequence([wait], StepRepeat.Once)), cancellation);
        var profile = await library.SaveAsync(new ProfileAsset { Id = AssetLibrary.NewId(), Name = "Farm du soir", Behavior = behavior.Id }, cancellation);
        var (_, leader) = await _play.EnterAsync(300, TestPlay.MapId, TestPlay.Account, TestPlay.CharacterId, "Meneuse");
        var account = TestPlay.Account with { Id = TestPlay.AccountId + 1 };
        var (connection, follower) = await _play.EnterAsync(301, TestPlay.MapId, account, OtherId, "Suiveuse");
        var stone = SoulCapture.Stones.Keys.First();
        var inventory = new InventoryContentEvent { Kamas = 5_000 };

        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 1, ItemId = stone, Quantity = 7 }, Position = InventoryItem.NotWorn });
        connection.Server(inventory);
        await follower.ProcessedAsync();

        var fights = host.Services.GetRequiredService<ActivityCatalog>().All.Single(activity => activity.Id == FightingModule.ActivityId);
        var given = library.Find<BehaviorAsset>(GivenAssets.BehaviorOf(fights.Id))!;

        await library.SaveAsync(new ProfileAsset { Id = AssetLibrary.NewId(), Name = "Âmes", Behavior = given.Id, Values = ProfileForms.ValuesOf(given, fights.Settings.Write(new FightSettings { CaptureSouls = true, Heal = false })) }, cancellation);

        var now = _play.Time.GetUtcNow();
        var context = await host.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation);

        await using (context)
        {
            context.Runs.AddRange(Run(1, "Meneuse", now.AddHours(-9), 120, 24_000), Run(2, "Suiveuse", now.AddHours(-9), 120, 18_000), Run(1, "Meneuse", now.AddHours(-3), 20, 24_000), Run(3, "Autre", now.AddHours(-3), 20, 18_000));
            await context.SaveChangesAsync(cancellation);
        }

        await TestHosts.PreparedAsync(host);

        var preferences = AppPreferences.Load(_directory.Combine("app.json"));
        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(TeamsViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer, preferences: preferences);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowTeams();

            var teams = main.Teams;

            Assert.True(teams.HasNone);
            Assert.Equal(["Meneuse + Suiveuse", "Meneuse + Autre"], teams.Results.Select(row => row.Members));
            Assert.Equal(("21 000 kamas/h", ""), (teams.Results[0].Received.Replace('\u202f', ' ').Replace('\u00a0', ' '), teams.Results[1].Received));

            // Everyone connected makes it, and it needs its leader's profile.
            teams.AddTeamCommand.Execute(null);
            Assert.Equal(["Meneuse", "Suiveuse"], teams.Members.Select(member => member.Name).Order());
            Assert.Equal((false, "Choisis le profil que joue le chef."), (teams.CanLaunch, teams.Blocked));

            if (teams.Members[0].Name is not "Meneuse")
                teams.LeadCommand.Execute(teams.Members[1].Id);

            teams.Profiles.Single(pick => pick.Name is "Farm du soir").Command.Execute(null);
            teams.Name = "Les deux";
            Assert.Equal((true, "Lancer l'équipe", ""), (teams.CanLaunch, teams.LaunchText, teams.Blocked));
            Assert.Equal(["Prêt", "Prêt"], teams.Members.Select(member => member.State));
            Shows("ready");

            // Kept as it is made, and never leaving without everyone.
            var kept = Assert.Single(AppPreferences.Load(preferences.Path).Teams);

            Assert.Equal(("Les deux", leader.Key.ToId(), profile.Id, AbsenceRule.Wait), (kept.Name, kept.Leader, kept.Profile, kept.Absence));

            // A profile that captures souls shows the stones each carries.
            teams.Profiles.Single(pick => pick.Name is "Âmes").Command.Execute(null);
            Assert.Equal(["", $"{localizer.Format("ItemNamed", stone)} × 7"], teams.Members.Select(member => member.Supplies));
            teams.Profiles.Single(pick => pick.Name is "Farm du soir").Command.Execute(null);

            teams.LaunchCommand.Execute(null);
            Assert.Equal("Les deux est partie.", main.Toasts.Recent[0].Text);
            await Waiting.UntilAsync(() =>
            {
                _play.Time.Advance(TimeSpan.FromMilliseconds(100));

                return _play.Bots.Groups.FollowersOf(leader.Key).Count is 1 && leader.Activity is { IsOver: false };
            });
            Assert.Equal((leader.Key, AbsenceRule.Wait), (_play.Bots.Groups.MasterOf(follower.Key)!.Value, _play.Bots.Groups.RuleOf(leader.Key)));

            // The leader waits for the one on another map: its name, why and since when.
            leader.WaitFor([new MissingMember(follower.Key, "Suiveuse", MemberAbsence.Away)]);
            _play.Time.Advance(TimeSpan.FromMinutes(3));
            main.Refresh();
            teams.Refresh(null);
            Assert.Equal("Attend Suiveuse, en route · depuis 3 min", teams.Blocked);
            Assert.Equal(["Mène", "Attendu"], teams.Members.Select(member => member.State));
            Assert.True(teams.IsPlaying);
            Shows("waiting");

            teams.StopCommand.Execute(null);
            await Waiting.UntilAsync(() => leader.Activity!.IsOver && follower.Activity!.IsOver);
            leader.WaitFor([]);

            // One gone: the team does not leave, unless it may go on without it.
            connection.Close();
            await Waiting.UntilAsync(() => !follower.IsConnected);
            main.Refresh();
            teams.Refresh(null);
            Assert.Equal((false, "Suiveuse n'est pas connecté."), (teams.CanLaunch, teams.Blocked));

            teams.RemoveCommand.Execute(follower.Key.ToId());
            Assert.Equal("Une équipe a besoin d'un chef et d'au moins un suiveur.", teams.Blocked);
            Assert.Equal("Suiveuse", Assert.Single(teams.Others).Name);
            teams.DeleteCommand.Execute(null);
            Assert.True(teams.HasNone);
            Assert.Empty(AppPreferences.Load(preferences.Path).Teams);
            window.Close();

            return true;

            void Shows(string name)
            {
                foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
                {
                    localizer.Use(language);
                    main.Refresh();
                    Dispatcher.UIThread.RunJobs();

                    var view = window.GetVisualDescendants().OfType<TeamsView>().Single(page => page.IsEffectivelyVisible);

                    Assert.Empty(Layouts.Cut(window, view, $"teams-{name}-{localizer.Culture.TwoLetterISOLanguageName}"));
                }

                localizer.Use(Localizer.French);
                main.Refresh();
            }
        }, cancellation);
    }
}
