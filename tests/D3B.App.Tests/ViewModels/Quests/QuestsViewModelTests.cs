using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Quests;
using D3B.Bot.Quests;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.ViewModels.Quests;

/// <summary>The quests' tab (D647): what the character finished marked, the bands of levels and the zones, and the ticked ones played.</summary>
public sealed class QuestsViewModelTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = new();
    private readonly Localizer _localizer = new(Localizer.English);
    private IHost? _host;

    private static QuestRowViewModel Row(QuestsViewModel page, int id)
    {
        return page.Rows.Single(row => row.Id == id);
    }

    // The glyphs of the test's pack are drawn, which needs the platform.
    private static Task<bool> OnTheUIThreadAsync(Func<Task> body)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(QuestsViewModelTests).Assembly).Dispatch(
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

        var (connection, bot) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        // A quest of no table: the server listed what the character finished.
        connection.Server(new QuestListEvent { Finished = { new FinishedQuest { QuestId = 1, Times = 1 } } });
        await bot.ProcessedAsync();

        var main = new MainViewModel(await TestHosts.RunningAsync(_host), _localizer);

        main.Refresh();
        main.ShowQuests();

        return (main, connection, bot);
    }

    [Fact]
    public Task TheTickedQuestsArePlayedOnTheCharacterShown()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, connection, bot) = await OpenedAsync();
            var page = main.Quests;

            page.ShowTabCommand.Execute(QuestTab.Quests);

            Assert.False(page.PlayCommand.CanExecute(null));

            page.PickAllCommand.Execute(null);

            // The quest to craft, the one that asks for it and the notice of a board unknown are the player's, the offering the keeper's;
            // those that wait for another come after those that wait for none (D648).
            Assert.Equal([TestPlay.FreeQuestId, TestPlay.ZoneQuestId, TestPlay.NextQuestId, TestPlay.DuringQuestId], page.Rows.Where(row => row.IsPicked).Select(row => row.Id));
            Assert.Equal("4 ticked", page.PickedText);
            Assert.True(page.PlayCommand.CanExecute(null));

            page.PlayCommand.Execute(null);

            Assert.Null(page.Character!.Error);
            Assert.NotNull(bot.Activity);

            Assert.Equal(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId }, await TestWalks.SentAsync(_play, connection, 1));
            Assert.False(page.PlayCommand.CanExecute(null));
            Assert.Contains("already playing", page.PlayTip, StringComparison.Ordinal);

            var run = bot.Activity!;

            run.Stop();
            await run.Completion;
        });
    }

    [Fact]
    public Task AQuestSaysWhichComesFirstAndTicksThatOneAlong()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, connection, bot) = await OpenedAsync();
            var page = main.Quests;

            page.ShowTabCommand.Execute(QuestTab.Quests);

            var next = Row(page, TestPlay.NextQuestId);
            var blocked = Row(page, TestPlay.BlockedQuestId);

            Assert.Equal((QuestStanding.Waiting, "after 1 quest", "First: #900"), (next.Standing, next.StandingText, next.Note));
            Assert.Equal((QuestStanding.Closed, "Needs first: #903", false), (blocked.Standing, blocked.Note, blocked.CanPick));

            next.IsPicked = true;

            Assert.Equal("1 ticked + 1 quest to do before", page.PickedText);

            page.OnlyOpen = true;

            Assert.DoesNotContain(page.Rows, row => row.IsBarred);

            connection.Server(new QuestFinishedEvent { QuestId = TestPlay.ZoneQuestId });
            await bot.ProcessedAsync();
            main.Refresh();

            Assert.Equal((QuestStanding.ToDo, null), (next.Standing, next.Note));
            Assert.Contains(next, page.Rows);
            Assert.Equal("1 ticked", page.PickedText);
        });
    }

    [Fact]
    public Task AQuestTheServerSaysFinishedIsMarkedAndTickedNoMore()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, connection, bot) = await OpenedAsync();
            var page = main.Quests;

            page.ShowTabCommand.Execute(QuestTab.Quests);
            Row(page, TestPlay.ZoneQuestId).IsPicked = true;

            Assert.Equal(QuestStanding.ToDo, Row(page, TestPlay.ZoneQuestId).Standing);

            connection.Server(new QuestStartedEvent { QuestId = TestPlay.ZoneQuestId });
            await bot.ProcessedAsync();
            main.Refresh();

            Assert.Equal(QuestStanding.UnderWay, Row(page, TestPlay.ZoneQuestId).Standing);

            connection.Server(new QuestFinishedEvent { QuestId = TestPlay.ZoneQuestId });
            await bot.ProcessedAsync();
            main.Refresh();

            var row = Row(page, TestPlay.ZoneQuestId);

            Assert.True(row.IsDone);
            Assert.False(row.IsPicked);
            Assert.False(row.CanPick);
            Assert.False(page.HasPicked);
            Assert.Equal("1 / 2", page.Groups.Single(group => group.Id == TestPlay.QuestZoneId).Count);

            page.HidesDone = true;

            Assert.DoesNotContain(page.Rows, shown => shown.Id == TestPlay.ZoneQuestId);

            // The achievement it counts for is under way, the quest marked in it.
            page.ShowTabCommand.Execute(QuestTab.QuestAchievements);

            var achievement = Row(page, TestPlay.QuestAchievementId);

            Assert.Equal(QuestStanding.UnderWay, achievement.Standing);
            Assert.Equal("1 / 2 quests", achievement.StandingText);
            Assert.Equal([true, false], achievement.Parts.Select(part => part.IsDone));
            Assert.Equal(QuestAutomation.Partial, achievement.Automation);
            Assert.False(Row(page, TestPlay.QuestAchievementId + 1).CanPick);
        });
    }

    [Fact]
    public Task ABandOfLevelsKeepsItsOwnAndTheTickedAchievementsMakeAProfile()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, _, _) = await OpenedAsync();
            var page = main.Quests;

            Assert.Equal(["Every level", "1–50", "51–100", "101–150", "151–200"], page.Bands.Select(band => band.Name));

            page.Bands[2].SelectCommand.Execute(null);

            Assert.True(page.IsEmpty);
            Assert.Equal("0", page.Groups[0].Count);

            page.Bands[1].SelectCommand.Execute(null);

            // The larva lives in the open, the archmonster nowhere.
            var row = Assert.Single(page.Rows);

            Assert.Equal(TestPlay.AchievementId, row.Id);
            Assert.Equal(QuestAutomation.Partial, row.Automation);
            Assert.Equal(2, row.Parts.Count);

            page.Query = "nothing of the kind";

            Assert.True(page.IsEmpty);

            page.Query = "";
            page.PickAllCommand.Execute(null);
            page.MostMonsters = 3;
            page.MakeProfileCommand.Execute(null);

            var profile = Assert.IsType<ProfileViewModel>(main.Profiles.Editing);

            // The first of the name is given with the app.
            Assert.Equal("Monster achievements 2", profile.EditName);
            var written = profile.Editor!.Write()!.Replace(" ", "", StringComparison.Ordinal);

            Assert.Contains($"\"achievements\":[{TestPlay.AchievementId}]", written, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"mostMonsters\":3", written, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"challenges\":\"hard\"", written, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public Task WithNoCharacterInGameNothingIsMarkedNorPlayed()
    {
        return OnTheUIThreadAsync(async () =>
        {
            _host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);

            var main = new MainViewModel(await TestHosts.RunningAsync(_host), _localizer);

            main.Refresh();
            main.ShowQuests();
            main.Quests.PickAllCommand.Execute(null);

            Assert.False(main.Quests.HasCharacter);
            Assert.All(main.Quests.Rows, row => Assert.Equal(QuestStanding.Unknown, row.Standing));
            Assert.Equal("1", main.Quests.Groups[0].Count);
            Assert.True(main.Quests.HasPicked);
            Assert.False(main.Quests.PlayCommand.CanExecute(null));
        });
    }
}
