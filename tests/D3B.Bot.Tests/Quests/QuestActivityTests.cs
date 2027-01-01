using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Fights;
using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;
using D3B.Bot.Journal;
using D3B.Bot.Prices;
using D3B.Bot.Quests;
using D3B.Bot.Runtime;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Quests;
using D3B.Data.Tests;
using D3B.Engine.World;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Quests;

/// <summary>The quests' activity (D645, D646): the notice taken, the NPC's marked replies given, the items asked for, and what it cannot do set aside with its reason.</summary>
public sealed class QuestActivityTests : IAsyncDisposable
{
    private const int NoticeInstanceId = 16_510;
    private const int KeeperActorId = -20_005;

    private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en");
    private static readonly NpcActionRequest _talk = new() { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId };

    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static QuestDetailsEvent Details(int quest, int step, params int[] objectives)
    {
        return new QuestDetailsEvent
        {
            Quest = new ActiveQuest { QuestId = quest, Step = new QuestStep { StepId = step, Objectives = { objectives.Select(objective => new QuestStepObjective { ObjectiveId = objective, Active = true }) } } },
        };
    }

    private static NpcReply Reply(int id, params (int Type, int Id)[] actions)
    {
        return new NpcReply { ReplyId = id, Actions = { actions.Select(action => new NpcReplyAction { Type = action.Type, Ids = { action.Id } }) } };
    }

    private static InventoryObject Ashes(int quantity)
    {
        return new InventoryObject { Item = new ObjectItem { Uid = 12, ItemId = TestPlay.Ash, Quantity = quantity }, Position = InventoryItem.NotWorn };
    }

    private static string Warning(QuestActivity activity)
    {
        return Assert.Single(activity.Report!.Warnings).Format.In(_english);
    }

    private static void Asked(TestConnection connection, int actor, params NpcReply[] replies)
    {
        connection.Server(new NpcDialogCreationEvent { MapId = TestPlay.InsideMapId, NpcActorId = actor });
        connection.Server(new NpcDialogQuestionEvent { MessageId = 1, Replies = { replies } });
    }

    /// <summary>The activity on the test's notice, which goes on past what it cannot do rather than wait for the player.</summary>
    private QuestActivity Activity(QuestSettings settings)
    {
        settings.WhenBlocked = QuestBlocking.Next;

        return new QuestActivity(settings, _play.World, _play.Tables, book: new QuestBook([new WantedNotice(TestPlay.InsideMapId, TestPlay.ChestElementId, TestPlay.NoticeQuestId)]));
    }

    /// <summary>Enters the inside map, whose element is a notice, the quests under way listed.</summary>
    private async Task<(TestConnection Connection, BotActor Bot)> InsideAsync(MapInformationEvent? information = null, params int[] active)
    {
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        if (information is not null)
            connection.Server(information);

        connection.Server(new QuestListEvent { Active = { active.Select(quest => new ActiveQuest { QuestId = quest }) } });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    [Fact]
    public async Task ANoticeIsTakenFromItsBoardAndSetAsideWhenNoWayLeadsToItsMonster()
    {
        var board = TestPlay.Information(301, TestPlay.InsideMapId);

        board.InteractiveElements.Add(new InteractiveElement { ElementId = TestPlay.ChestElementId, InteractiveId = 1, OnCurrentMap = true, EnabledSkills = { new InteractiveSkill { SkillId = 184, InstanceId = NoticeInstanceId } } });

        var (connection, bot) = await InsideAsync(board);
        var activity = Activity(new QuestSettings { Mode = QuestMode.Wanted });
        var run = bot.StartActivity(activity);

        Assert.Equal(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = NoticeInstanceId }, await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = 184 });

        Assert.Equal(new WantedNoticeRequest { QuestId = TestPlay.NoticeQuestId }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new QuestStartedEvent { QuestId = TestPlay.NoticeQuestId });
        Assert.Equal(new DialogLeaveRequest(), await TestWalks.SentAsync(_play, connection, 3));
        connection.Server(new DialogLeaveEvent());

        // The client asks for the details by itself; without it, the bot does.
        Assert.Equal(new QuestDetailsRequest { QuestId = TestPlay.NoticeQuestId }, await TestWalks.SentAsync(_play, connection, 4));
        connection.Server(Details(TestPlay.NoticeQuestId, 92, TestPlay.PreyObjectiveId));

        // The larvae live outside, where the test's world has no way: a real hunt would set off.
        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Contains("was not found", Warning(activity), StringComparison.Ordinal);
    }

    private static MapActorShownEvent Larva(long group, int cell)
    {
        return new MapActorShownEvent
        {
            Actors =
            {
                new Actor
                {
                    Id = group,
                    Disposition = new ActorDisposition { CellId = cell },
                    Information = new ActorInformation { Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = new MonsterGroup { Main = new GroupMonster { MonsterId = TestPlay.LarvaId, Grade = 1, Level = 10 } } } } },
                },
            },
        };
    }

    // Two ashes held of the five asked for, a group that drops them beside the character.
    private static async Task<(TestConnection Connection, BotActor Bot, QuestActivity Activity)> LackingAshesAsync(TestPlay play, long group)
    {
        const int cell = 412;

        var (connection, bot) = await play.EnterAsync(cell);

        connection.Server(Larva(group, cell));
        connection.Server(new QuestListEvent { Active = { new ActiveQuest { QuestId = TestPlay.ZoneQuestId } } });
        connection.Server(Details(TestPlay.ZoneQuestId, 90, TestPlay.BringObjectiveId));
        connection.Server(new ObjectAddedEvent { Object = Ashes(2) });
        play.Bots.Ledger.Remember(TestPlay.Key.AccountId, ImmutableDictionary<int, long>.Empty, DateTimeOffset.UnixEpoch);
        await bot.ProcessedAsync();

        return (connection, bot, new QuestActivity(new QuestSettings { Categories = [TestPlay.QuestZoneId], Heal = false, WhenBlocked = QuestBlocking.Next }, play.World, play.Tables));
    }

    [Fact]
    public async Task WhatDropsOnlyInADungeonIsNotFoughtFor()
    {
        await using var play = new TestPlay();
        var (connection, bot, activity) = await LackingAshesAsync(play, -3);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, bot.StartActivity(activity).Completion));
        Assert.Empty(connection.Sent);
        Assert.Contains("missing", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhatAnNpcAsksForIsFoughtForWhereItDropsAndNoLongerOnceHeld()
    {
        const long group = -3;

        await using var play = TestPlay.WithAnOpenSubArea();

        var (connection, bot, activity) = await LackingAshesAsync(play, group);
        var run = bot.StartActivity(activity);

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = group }, await TestWalks.SentAsync(play, connection, 1));

        var doing = activity.Report!.Doing;

        Assert.StartsWith("Fights for what", doing.Format.In(_english), StringComparison.Ordinal);
        Assert.Equal([2L, 5L], doing.Values.Skip(1).Take(2).Select(value => value.Id));

        run.Stop();
        await run.Completion;

        // The bags hold them all: the NPC is sought instead, whom no way of the test's world leads to from here.
        connection.Server(new ObjectAddedEvent { Object = Ashes(5) });
        await bot.ProcessedAsync();
        run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.DoesNotContain(connection.Sent.Skip(1), sent => sent is AttackMonsterRequest);
        Assert.DoesNotContain("missing", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANoticesMonsterIsAttackedAndTwoFightsLostSetItAside()
    {
        const int cell = 412;
        const long group = -3;

        var (connection, bot) = await _play.EnterAsync(cell);

        connection.Server(Larva(group, cell));
        connection.Server(new QuestListEvent { Active = { new ActiveQuest { QuestId = TestPlay.NoticeQuestId } } });
        connection.Server(Details(TestPlay.NoticeQuestId, 92, TestPlay.PreyObjectiveId));
        await bot.ProcessedAsync();

        var activity = Activity(new QuestSettings { Mode = QuestMode.Wanted, Heal = false });
        var run = bot.StartActivity(activity);

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = group }, await connection.SentAsync(1));
        Assert.Contains("hunts", activity.Report!.Doing.Format.In(_english), StringComparison.Ordinal);

        run.Stop();
        await run.Completion;

        var lost = new FightEnd(FightOutcome.Lost, 0, 0, ImmutableSortedDictionary<int, int>.Empty);

        Assert.Equal(InterruptionResponse.Resume, activity.OnFightOver(lost, InterruptionResponse.Resume));
        Assert.Equal(InterruptionResponse.Resume, activity.OnFightOver(lost, InterruptionResponse.Resume));
        Assert.Equal(ActivityOutcome.Done, await bot.StartActivity(activity).Completion);
        Assert.Contains("two fights lost", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMonsterIsBroughtBackByTheReplyThatFinishesTheStep()
    {
        var (connection, bot) = await InsideAsync(null, TestPlay.NoticeQuestId);

        connection.Server(Details(TestPlay.NoticeQuestId, 92, TestPlay.JailObjectiveId));
        await bot.ProcessedAsync();

        var book = new QuestBook();
        var measured = new List<QuestTime>();

        book.Times.Measured += measured.Add;

        var activity = new QuestActivity(new QuestSettings { Mode = QuestMode.Wanted, WhenBlocked = QuestBlocking.Next }, _play.World, _play.Tables, book: book);
        var run = bot.StartActivity(activity);

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, TestPlay.WayActorId, Reply(5), Reply(6, (NpcReplyMark.FinishesStep, 92)));

        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.NoticeQuestId, ObjectiveId = TestPlay.JailObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.NoticeQuestId });
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Empty(activity.Report!.Warnings);

        // What the step took is kept, for the time of those to come (D812).
        Assert.True(Assert.Single(measured).Seconds > 0);
        Assert.Equal("Quest finished: {0}", Assert.Single(bot.Journal.All().OfType<ActivityNoteEntry>()).Note.Format.In(_english));
    }

    [Fact]
    public async Task AQuestIsStartedThroughTheRepliesThatDoNothingAndSetAsideOnceAnItemLacks()
    {
        var (connection, bot) = await InsideAsync();

        connection.Server(new ObjectAddedEvent { Object = Ashes(2) });
        _play.Bots.Ledger.Remember(TestPlay.Key.AccountId, ImmutableDictionary<int, long>.Empty.Add(TestPlay.Ash, 1), DateTimeOffset.UnixEpoch);
        await bot.ProcessedAsync();

        var activity = Activity(new QuestSettings { Categories = [TestPlay.QuestZoneId] });
        var run = bot.StartActivity(activity);

        // The reply that does something else, a journey for one, is never given.
        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, TestPlay.WayActorId, Reply(5, (12, 77)), Reply(6));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new NpcDialogQuestionEvent { MessageId = 2, Replies = { Reply(7), Reply(8, (NpcReplyMark.StartsQuest, TestPlay.ZoneQuestId)) } });
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 8 }, await TestWalks.SentAsync(_play, connection, 3));
        connection.Server(new QuestStartedEvent { QuestId = TestPlay.ZoneQuestId });
        connection.Server(Details(TestPlay.ZoneQuestId, 90, TestPlay.BringObjectiveId));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        // Five ashes asked for, three held with the bank's; the other quest of the zone, a craft, was never started.
        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(3, connection.Sent.Count);
        Assert.Contains("missing", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFirstRefusalOfAnNpcIsAskedAgainAndOneThatNeverOffersIsLeft()
    {
        var (connection, bot) = await InsideAsync();
        var activity = Activity(new QuestSettings { Quests = [TestPlay.ZoneQuestId] });
        var run = bot.StartActivity(activity);

        for (var talk = 1; talk <= 4; talk++)
        {
            Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, talk));
            connection.Server(new NpcActionErrorEvent());
        }

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Contains("does not offer", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AQuestChosenHasTheOneItAsksForDoneFirstAndIsTakenAsItsNpcOffersItAtOnce()
    {
        var (connection, bot) = await InsideAsync();
        var activity = Activity(new QuestSettings { Quests = [TestPlay.NextQuestId] });
        var run = bot.StartActivity(activity);

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, TestPlay.WayActorId, Reply(5, (NpcReplyMark.StartsQuest, TestPlay.ZoneQuestId)));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 5 }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new QuestStartedEvent { QuestId = TestPlay.ZoneQuestId });
        connection.Server(Details(TestPlay.ZoneQuestId, 91, TestPlay.LastObjectiveId));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        // As it ends the first, the NPC offers the next, beside a reply that turns it down.
        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 3));
        Asked(connection, TestPlay.WayActorId, Reply(6, (NpcReplyMark.MeetsObjectives, TestPlay.LastObjectiveId)));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, 4));
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.ZoneQuestId, ObjectiveId = TestPlay.LastObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.ZoneQuestId });
        connection.Server(new NpcDialogQuestionEvent { MessageId = 2, Replies = { Reply(7), Reply(8, (NpcReplyMark.StartsQuest, TestPlay.NextQuestId)) } });
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 8 }, await TestWalks.SentAsync(_play, connection, 5));
        connection.Server(new QuestStartedEvent { QuestId = TestPlay.NextQuestId });
        connection.Server(Details(TestPlay.NextQuestId, 95, TestPlay.NextObjectiveId));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 6));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task ABranchOfTheTalkNotTriedIsReachedAgainAndAnNpcWithNothingLeftToSayIsLeftAtOnce()
    {
        var (connection, bot) = await InsideAsync();
        var activity = Activity(new QuestSettings { Quests = [TestPlay.FreeQuestId] });
        var run = bot.StartActivity(activity);
        var sent = 0;

        foreach (var branch in new[] { 7, 8 })
        {
            Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, ++sent));
            Asked(connection, TestPlay.WayActorId, Reply(6));
            Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, ++sent));
            connection.Server(new NpcDialogQuestionEvent { MessageId = 2, Replies = { Reply(7), Reply(8) } });
            Assert.Equal(new NpcDialogReplyRequest { ReplyId = branch }, await TestWalks.SentAsync(_play, connection, ++sent));
            connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });
        }

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(sent, connection.Sent.Count);
        Assert.Contains("does not offer", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AQuestOpenOnlyDuringAnotherIsStartedBeforeTheOtherGoesOn()
    {
        var (connection, bot) = await InsideAsync();

        connection.Server(new QuestListEvent { Finished = { new FinishedQuest { QuestId = TestPlay.ZoneQuestId, Times = 1 } }, Active = { new ActiveQuest { QuestId = TestPlay.NextQuestId } } });
        connection.Server(Details(TestPlay.NextQuestId, 95, TestPlay.NextObjectiveId));
        await bot.ProcessedAsync();

        var activity = Activity(new QuestSettings { Categories = [TestPlay.ChainZoneId] });
        var run = bot.StartActivity(activity);

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Assert.StartsWith("Goes to take", activity.Report!.Doing.Format.In(_english), StringComparison.Ordinal);

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AQuestThatNeedsOneTheBotCannotDoSaysWhich()
    {
        var (connection, bot) = await InsideAsync();
        var activity = Activity(new QuestSettings { Quests = [TestPlay.BlockedQuestId] });

        Assert.Equal(ActivityOutcome.Done, await bot.StartActivity(activity).Completion);
        Assert.Empty(connection.Sent);
        Assert.Contains("which the bot cannot do", Warning(activity), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AGateNamesTheWholeChainOfQuestsToDoFirst()
    {
        var (connection, bot) = await InsideAsync();

        connection.Server(new QuestStartedEvent { QuestId = TestPlay.NoticeQuestId });
        await bot.ProcessedAsync();

        var quests = _play.Tables.Quests;
        var planner = new QuestPlanner(quests, _play.World.Atlas);

        QuestGate Of(int id, CharacterState state)
        {
            Assert.True(quests.TryGetQuest(id, out var quest));

            return QuestGates.Of(quests, planner, _play.Tables.Breeds, state, DateTimeOffset.UnixEpoch, QuestAutomation.Partial).GateOf(quest);
        }

        var state = bot.State;

        Assert.Equal((QuestAccess.Open, TestPlay.InsideMapId), (Of(TestPlay.FreeQuestId, state).Access, Of(TestPlay.FreeQuestId, state).Start.MapId));
        Assert.Equal([TestPlay.ZoneQuestId, TestPlay.NextQuestId], Of(TestPlay.DuringQuestId, state).First);
        Assert.Equal((QuestAccess.Closed, TestPlay.SoulsQuestId), (Of(TestPlay.BlockedQuestId, state).Access, Of(TestPlay.BlockedQuestId, state).BlockedBy));

        // Once the quest it needs under way is finished, it is closed for good.
        Assert.Equal(QuestAccess.Closed, Of(TestPlay.DuringQuestId, state with { FinishedQuests = [TestPlay.ZoneQuestId, TestPlay.NextQuestId] }).Access);
        Assert.Equal(QuestAccess.Closed, Of(TestPlay.FreeQuestId, state with { Level = 3 }).Access);
        Assert.Equal('>', Of(TestPlay.FreeQuestId, state with { Level = 3 }).Unmet!.Value.Comparison);
    }

    [Fact]
    public async Task TheOfferingOfTheDayIsTheOneTheKeeperOffersAndIsGivenFromTheBags()
    {
        var temple = TestPlay.Information(301, TestPlay.InsideMapId);

        temple.Actors.Add(new Actor { Id = KeeperActorId, Disposition = new ActorDisposition { CellId = 330 }, Information = new ActorInformation { Roleplay = new RoleplayActor { Npc = new NpcActor { NpcId = AlmanaxTemple.KeeperNpcId } } } });

        var (connection, bot) = await InsideAsync(temple);

        connection.Server(new ObjectAddedEvent { Object = Ashes(3) });
        await bot.ProcessedAsync();

        var run = bot.StartActivity(Activity(new QuestSettings { Mode = QuestMode.Almanax }));
        var talk = new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = KeeperActorId };

        Assert.Equal(talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, KeeperActorId, Reply(5, (NpcReplyMark.StartsQuest, TestPlay.ZoneQuestId)), Reply(6, (NpcReplyMark.StartsQuest, TestPlay.OfferingQuestId)));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new QuestStartedEvent { QuestId = TestPlay.OfferingQuestId });
        connection.Server(Details(TestPlay.OfferingQuestId, 93, TestPlay.OfferingObjectiveId));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(talk, await TestWalks.SentAsync(_play, connection, 3));
        Asked(connection, KeeperActorId, Reply(9, (NpcReplyMark.MeetsObjectives, TestPlay.OfferingObjectiveId)));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 9 }, await TestWalks.SentAsync(_play, connection, 4));
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.OfferingQuestId, ObjectiveId = TestPlay.OfferingObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.OfferingQuestId });
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(4, connection.Sent.Count);
    }

    [Fact]
    public async Task OneQuestIsGoneOnWithRatherThanAnotherTakenWhereTheCharacterStands()
    {
        var board = TestPlay.Information(301, TestPlay.InsideMapId);

        board.InteractiveElements.Add(new InteractiveElement { ElementId = TestPlay.ChestElementId, InteractiveId = 1, OnCurrentMap = true, EnabledSkills = { new InteractiveSkill { SkillId = 184, InstanceId = NoticeInstanceId } } });

        var (connection, bot) = await InsideAsync(board, TestPlay.FreeQuestId);

        connection.Server(Details(TestPlay.FreeQuestId, 98, TestPlay.FreeObjectiveId));
        await bot.ProcessedAsync();

        // The notice hangs on this very map, and is chosen too.
        var activity = Activity(new QuestSettings { Quests = [TestPlay.NoticeQuestId, TestPlay.FreeQuestId] });
        var run = bot.StartActivity(activity);

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Assert.Equal((TestPlay.FreeQuestId, TestPlay.FreeObjectiveId), (activity.Agenda.QuestId, activity.Agenda.ObjectiveId));
        Assert.Equal([TestPlay.NoticeQuestId], activity.Agenda.Next);

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AQuestItCannotGoOnWithIsWaitedForUntilThePlayerDoesItsStep()
    {
        var (connection, bot) = await InsideAsync(null, TestPlay.SoulsQuestId);

        connection.Server(Details(TestPlay.SoulsQuestId, 94, TestPlay.SoulsObjectiveId));
        await bot.ProcessedAsync();

        var activity = new QuestActivity(new QuestSettings { Quests = [TestPlay.SoulsQuestId, TestPlay.FreeQuestId], MostLevel = 9 }, _play.World, _play.Tables);
        var run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => activity.Agenda.QuestId is TestPlay.FreeQuestId);
        run.Stop();
        await run.Completion;

        // Alone, there is nothing to do but wait for the player, whatever time passes.
        var book = new QuestBook();

        activity = new QuestActivity(new QuestSettings { Quests = [TestPlay.SoulsQuestId] }, _play.World, _play.Tables, book: book);
        run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => activity.Agenda.IsWaiting);

        // The step is noted for the player, whatever becomes of the run (D811).
        var hand = Assert.Single(book.Hands.All.Values);

        Assert.Equal((TestPlay.SoulsQuestId, TestPlay.SoulsObjectiveId, true), (hand.QuestId, hand.ObjectiveId, hand.IsOpen));
        Assert.Contains("by hand", activity.Report!.Doing.Format.In(_english), StringComparison.Ordinal);
        Assert.Equal((TestPlay.SoulsQuestId, true), (Assert.Single(activity.Agenda.Blocked).QuestId, activity.Agenda.Blocked[0].IsUnderWay));
        Assert.Contains(bot.Journal.All(), entry => entry is ActivityNoteEntry { Note: var text } && text.Format.In(_english).Contains("by hand", StringComparison.Ordinal));
        _play.Time.Advance(TimeSpan.FromMinutes(10));
        Assert.False(run.Completion.IsCompleted);

        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.SoulsQuestId, ObjectiveId = TestPlay.SoulsObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.SoulsQuestId });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Empty(activity.Agenda.Blocked);
        Assert.False(Assert.Single(book.Hands.All.Values).IsOpen);
        Assert.False(book.Times.IsMeasured(QuestStepKind.Place));
    }

    [Fact]
    public async Task ABlockedQuestPassedOverLeavesTheOthersTheirTurn()
    {
        var (connection, bot) = await InsideAsync(null, TestPlay.SoulsQuestId);

        connection.Server(Details(TestPlay.SoulsQuestId, 94, TestPlay.SoulsObjectiveId));
        await bot.ProcessedAsync();

        var activity = new QuestActivity(new QuestSettings { Quests = [TestPlay.SoulsQuestId] }, _play.World, _play.Tables);
        var run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => activity.Agenda.IsWaiting);
        activity.Pass(TestPlay.SoulsQuestId);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
    }

    [Fact]
    public async Task AStepWithNoPlaceIsDoneWhereTheGuideLeadsAndTheWayIsLearned()
    {
        using var directory = new TemporaryDirectory();
        using var guide = StubGuide.GuideOf(_play, new StubGuide("<p>Allez en [4,-18].</p>"), directory.Combine("guide"));

        var (connection, bot) = await InsideAsync(null, TestPlay.GuidedQuestId);

        connection.Server(Details(TestPlay.GuidedQuestId, 99, TestPlay.GuidedObjectiveId));
        await bot.ProcessedAsync();

        var activity = new QuestActivity(new QuestSettings { Quests = [TestPlay.GuidedQuestId] }, _play.World, _play.Tables, guide: guide);
        var run = bot.StartActivity(activity);

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Assert.NotNull(activity.Agenda.Guide);
        Asked(connection, TestPlay.WayActorId, Reply(5), Reply(6, (NpcReplyMark.MeetsObjectives, TestPlay.GuidedObjectiveId)));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.GuidedQuestId, ObjectiveId = TestPlay.GuidedObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.GuidedQuestId });
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
    }

    [Fact]
    public async Task WhatStandsWhereAnObjectiveIsSaidToBeIsUsedBeforeItsNpcsAndTheTextItOpensIsLeft()
    {
        // Measured on the owner's quest: a mural left open, under which the server refused every walk (D725).
        using var directory = new TemporaryDirectory();
        using var guide = StubGuide.GuideOf(_play, new StubGuide("<p>Rien.</p>"), directory.Combine("guide"));

        var information = TestPlay.Information(301, TestPlay.InsideMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.ChestElementId,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = WorldPathfinder.DoorSkillId, InstanceId = NoticeInstanceId } },
        });

        var (connection, bot) = await InsideAsync(information, TestPlay.SeekQuestId);

        connection.Server(Details(TestPlay.SeekQuestId, 108, TestPlay.SeekObjectiveId));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.SeekQuestId], Heal = false }, _play.World, _play.Tables, guide: guide));

        // The mural first, then its text left, and only then those who stand there.
        Assert.Equal(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = NoticeInstanceId }, await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = WorldPathfinder.DoorSkillId });
        connection.Server(new DocumentReadingBeginEvent { DocumentId = 760 });
        Assert.IsType<DialogLeaveRequest>(await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new DialogLeaveEvent());
        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 3));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task WhatIsToBeFoundSomewhereIsLookedForThereBeforeAnyHunt()
    {
        // Measured on the owner's quest: eight minutes of fights for a wood that lay at the coordinates given (D729).
        const int cell = 412;

        using var directory = new TemporaryDirectory();
        using var guide = StubGuide.GuideOf(_play, new StubGuide("<p>Rien.</p>"), directory.Combine("guide"));

        var (connection, bot) = await _play.EnterAsync(cell);

        connection.Server(Larva(-3, cell));
        connection.Server(new QuestListEvent { Active = { new ActiveQuest { QuestId = TestPlay.SeekQuestId } } });
        connection.Server(Details(TestPlay.SeekQuestId, 108, TestPlay.SeekObjectiveId));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.SeekQuestId], Heal = false }, _play.World, _play.Tables, guide: guide));

        // What drops it stands under the character's nose, and it leaves for the place.
        Assert.IsType<MapMovementRequest>(await TestWalks.SentAsync(_play, connection, 1));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AReplyMarkedForTheObjectiveThatMeetsNothingIsGivenTwiceAtMost()
    {
        // Measured on the owner's quest: a reply that waits for four other objectives, given five times in a row (D729).
        var (connection, bot) = await InsideAsync(null, TestPlay.FreeQuestId);

        connection.Server(Details(TestPlay.FreeQuestId, 98, TestPlay.FreeObjectiveId));
        await bot.ProcessedAsync();

        var activity = Activity(new QuestSettings { Quests = [TestPlay.FreeQuestId] });
        var run = bot.StartActivity(activity);

        for (var sent = 0; sent < 4;)
        {
            Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, ++sent));
            Asked(connection, TestPlay.WayActorId, Reply(6, (NpcReplyMark.MeetsObjectives, TestPlay.FreeObjectiveId)));
            Assert.Equal(new NpcDialogReplyRequest { ReplyId = 6 }, await TestWalks.SentAsync(_play, connection, ++sent));
            connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });
        }

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(4, connection.Sent.Count);
    }

    [Fact]
    public async Task WordsThatNameAMonsterAreFoughtForWhereItLives()
    {
        const int cell = 412;

        using var directory = new TemporaryDirectory();
        using var guide = StubGuide.GuideOf(_play, new StubGuide("<p>Rien.</p>"), directory.Combine("guide"));

        var (connection, bot) = await _play.EnterAsync(cell);

        connection.Server(Larva(-3, cell));
        connection.Server(new QuestListEvent { Active = { new ActiveQuest { QuestId = TestPlay.WordsQuestId } } });
        connection.Server(Details(TestPlay.WordsQuestId, 102, TestPlay.WordsObjectiveId));
        await bot.ProcessedAsync();

        var activity = new QuestActivity(new QuestSettings { Quests = [TestPlay.WordsQuestId], Heal = false }, _play.World, _play.Tables, guide: guide);
        var run = bot.StartActivity(activity);
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = -3 }, await TestWalks.SentAsync(_play, connection, 1));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task TheReplyTheGuideQuotesComesFirstAndTheOneThatStartsAFightLast()
    {
        using var directory = new TemporaryDirectory();
        using var guide = StubGuide.GuideOf(_play, new StubGuide("<p>Allez en [4,-18] et choisissez « Demander son chemin ».</p>"), directory.Combine("guide"));

        var (connection, bot) = await InsideAsync(null, TestPlay.GuidedQuestId);

        connection.Server(Details(TestPlay.GuidedQuestId, 99, TestPlay.GuidedObjectiveId));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.GuidedQuestId] }, _play.World, _play.Tables, guide: guide));

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, TestPlay.WayActorId, Reply(4, (NpcReplyMark.StartsFight, 1)), Reply(5), Reply(6, (195, 100)), Reply(TestPlay.NamedReplyId));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = TestPlay.NamedReplyId }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new NpcDialogQuestionEvent { MessageId = 1, Replies = { Reply(4, (NpcReplyMark.StartsFight, 1)), Reply(5), Reply(6, (195, 100)) } });
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 5 }, await TestWalks.SentAsync(_play, connection, 3));
        connection.Server(new NpcDialogQuestionEvent { MessageId = 1, Replies = { Reply(4, (NpcReplyMark.StartsFight, 1)), Reply(5), Reply(6, (195, 100)) } });
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 4 }, await TestWalks.SentAsync(_play, connection, 4));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task WhomAnObjectiveAsksForWhereItBeganIsLookedForAgainAfterLeavingTheMap()
    {
        // The server shows this map with no NPC: it shows a new one only to who comes in again.
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.OtherInsideMapId);

        connection.Server(new QuestListEvent { Active = { new ActiveQuest { QuestId = TestPlay.WordsQuestId } } });
        connection.Server(Details(TestPlay.WordsQuestId, 103, TestPlay.MeetObjectiveId));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.WordsQuestId] }, _play.World, _play.Tables));

        // It walks to the way out rather than give the map up.
        Assert.IsType<MapMovementRequest>(await TestWalks.SentAsync(_play, connection, 1));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AReplyThatMeetsAnotherObjectiveIsTakenAndTheOneBegunIsTriedAnewAfterIt()
    {
        // D680: one NPC holds several of the quest's objectives, and says something else once the first is met.
        var met = Reply(8, (NpcReplyMark.MeetsObjectives, TestPlay.BringObjectiveId));
        var (connection, bot) = await InsideAsync(null, TestPlay.ZoneQuestId);

        connection.Server(Details(TestPlay.ZoneQuestId, 91, TestPlay.LastObjectiveId, TestPlay.BringObjectiveId));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.ZoneQuestId] }, _play.World, _play.Tables));

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, TestPlay.WayActorId, Reply(5), met);
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 8 }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.ZoneQuestId, ObjectiveId = TestPlay.BringObjectiveId });
        connection.Server(Details(TestPlay.ZoneQuestId, 91, TestPlay.LastObjectiveId));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 3));
        Asked(connection, TestPlay.WayActorId, Reply(5), met);
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 5 }, await TestWalks.SentAsync(_play, connection, 4));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task WhatThePlayerShowedIsDoneAgainThoughTheReplyIsMarkedForSomethingElse()
    {
        var book = new QuestBook([]);

        book.Learn(new QuestLesson(TestPlay.GuidedObjectiveId, TestPlay.InsideMapId, TestPlay.WayNpcId, 0, [8]));

        var (connection, bot) = await InsideAsync(null, TestPlay.GuidedQuestId);

        connection.Server(Details(TestPlay.GuidedQuestId, 99, TestPlay.GuidedObjectiveId));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.GuidedQuestId] }, _play.World, _play.Tables, book: book));

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Asked(connection, TestPlay.WayActorId, Reply(5), Reply(8, (77, 1)));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 8 }, await TestWalks.SentAsync(_play, connection, 2));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AStepShownIsDoneAgainActAfterAct()
    {
        var book = new QuestBook([]);

        book.Learn(new QuestLesson(TestPlay.GuidedObjectiveId, TestPlay.InsideMapId, TestPlay.WayNpcId, 0, [8])
        {
            Acts = [new QuestAct(TestPlay.InsideMapId, 0, 0, TestPlay.Bread, []), new QuestAct(TestPlay.InsideMapId, TestPlay.WayNpcId, 0, 0, [5, 8])],
        });

        var (connection, bot) = await InsideAsync(null, TestPlay.GuidedQuestId);

        connection.Server(Details(TestPlay.GuidedQuestId, 99, TestPlay.GuidedObjectiveId));
        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 12, ItemId = TestPlay.Bread, Quantity = 1 }, Position = InventoryItem.NotWorn } });
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.GuidedQuestId] }, _play.World, _play.Tables, book: book));

        Assert.IsType<ObjectUseRequest>(await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(new ObjectDeletedEvent { Uid = 12 });
        connection.Server(new InventoryWeightEvent { Weight = 1, MaxWeight = 1_000 });
        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 2));
        Asked(connection, TestPlay.WayActorId, Reply(5), Reply(9));
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 5 }, await TestWalks.SentAsync(_play, connection, 3));
        connection.Server(new NpcDialogQuestionEvent { MessageId = 2, Replies = { Reply(8), Reply(9) } });
        Assert.Equal(new NpcDialogReplyRequest { ReplyId = 8 }, await TestWalks.SentAsync(_play, connection, 4));
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.GuidedQuestId, ObjectiveId = TestPlay.GuidedObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.GuidedQuestId });
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
    }

    [Fact]
    public async Task WhatAStepAsksToCraftIsCraftedInTheWorkshopOfItsMap()
    {
        const int workshop = 5_511;

        var map = TestPlay.Information(301, TestPlay.InsideMapId);

        map.InteractiveElements.Add(new InteractiveElement { ElementId = TestPlay.ChestElementId, InteractiveId = 1, OnCurrentMap = true, EnabledSkills = { new InteractiveSkill { SkillId = TestPlay.CraftSkill, InstanceId = workshop } } });

        var (connection, bot) = await InsideAsync(map, TestPlay.CraftQuestId);

        connection.Server(Details(TestPlay.CraftQuestId, 104, TestPlay.CraftObjectiveId));
        connection.Server(new JobExperiencesEvent { Jobs = { new JobExperience { JobId = TestPlay.Lumberjack, Level = 1 } } });
        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 12, ItemId = TestPlay.Chestnut, Quantity = 2 }, Position = InventoryItem.NotWorn } });
        await bot.ProcessedAsync();

        var means = new CraftMeans(_play.World, _play.Tables, _play.Maps, new HarvestSightings(), new GraphicSkills(), _play.Places, new Regrowths(), new PriceBook(), _play.Time);
        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.CraftQuestId] }, _play.World, _play.Tables, means: means));

        Assert.Equal(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = workshop }, await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.ChestElementId, SkillId = TestPlay.CraftSkill });
        connection.Server(new CraftStartedEvent { SkillId = TestPlay.CraftSkill });
        Assert.Equal(new CraftRecipeRequest { ItemId = TestPlay.Ash }, await TestWalks.SentAsync(_play, connection, 2));
        connection.Server(new ExchangeObjectsAddedEvent());
        Assert.IsType<ExchangeReadyRequest>(await TestWalks.SentAsync(_play, connection, 3));
        connection.Server(new CraftResultEvent { Result = CraftResult.Success });
        connection.Server(new QuestObjectiveMetEvent { QuestId = TestPlay.CraftQuestId, ObjectiveId = TestPlay.CraftObjectiveId });
        connection.Server(new QuestFinishedEvent { QuestId = TestPlay.CraftQuestId });
        Assert.Equal(new DialogLeaveRequest(), await TestWalks.SentAsync(_play, connection, 4));
        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
    }

    [Theory]
    [InlineData("PL>29&Sc=993", "AsideSeason")]
    [InlineData("Ps=1&Pa=2&PL>29&Qf=56", "AsideSide")]
    [InlineData("PL>149&(PO!32113|DM>29,32113)", "AsideHour")]
    [InlineData("PL>29&PJ>26,79&PZ=1", "AsideJob")]
    [InlineData("PL>29&Qf=56", "AsideNotOffered")]
    public void WhatKeepsAQuestFromBeingOfferedIsSaidWhenItsCriterionTells(string criterion, string reason)
    {
        Assert.Equal(reason, QuestGate.KeyOf(criterion, "AsideNotOffered"));
    }

    [Fact]
    public async Task AMonsterOfTheQuestsOwnIsAttackedWhereTheGuideLeads()
    {
        const long groupId = -20_010;

        using var directory = new TemporaryDirectory();
        using var guide = StubGuide.GuideOf(_play, new StubGuide("<p>Allez en [4,-18].</p>"), directory.Combine("guide"));

        var (connection, bot) = await InsideAsync(null, TestPlay.BeastQuestId);

        connection.Server(Details(TestPlay.BeastQuestId, 101, TestPlay.BeastObjectiveId));
        connection.Server(new MapActorShownEvent
        {
            Actors =
            {
                new Actor
                {
                    Id = groupId,
                    Disposition = new ActorDisposition { CellId = 301 },
                    Information = new ActorInformation { Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = new MonsterGroup { Main = new GroupMonster { MonsterId = TestPlay.ArchmonsterId, Grade = 1, Level = 5 } } } } },
                },
            },
        });
        await bot.ProcessedAsync();

        var run = bot.StartActivity(new QuestActivity(new QuestSettings { Quests = [TestPlay.BeastQuestId] }, _play.World, _play.Tables, guide: guide));

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = groupId }, await TestWalks.SentAsync(_play, connection, 1));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task ADungeonsBossIsSoughtThroughItsDungeonAndItsKeyWaitedFor()
    {
        var (connection, bot) = await InsideAsync(null, TestPlay.BossQuestId);

        connection.Server(Details(TestPlay.BossQuestId, 100, TestPlay.BossObjectiveId));
        _play.Bots.Ledger.Remember(TestPlay.Key.AccountId, ImmutableDictionary<int, long>.Empty, DateTimeOffset.UnixEpoch);
        await bot.ProcessedAsync();

        var activity = new QuestActivity(new QuestSettings { Quests = [TestPlay.BossQuestId] }, _play.World, _play.Tables);
        var run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => activity.Agenda.IsWaiting);
        Assert.Contains("key of the dungeon", activity.Report!.Doing.Format.In(_english), StringComparison.Ordinal);
        Assert.Empty(connection.Sent);

        // The key in the bags, the dungeon's door is what comes next: its keeper is talked to.
        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 30, ItemId = TestPlay.DungeonKeyId, Quantity = 1 }, Position = InventoryItem.NotWorn } });

        Assert.Equal(_talk, await TestWalks.SentAsync(_play, connection, 1));
        Assert.StartsWith("“{0}”: does the dungeon", activity.Report!.Doing.Format.In(_english), StringComparison.Ordinal);

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AQuestIsAsAutomaticAsItsLeastObjective()
    {
        await using var dungeon = new TestPlay();
        var book = new QuestBook([new WantedNotice(TestPlay.InsideMapId, TestPlay.ChestElementId, TestPlay.NoticeQuestId)]);
        var planner = new QuestPlanner(_play.Tables.Quests, _play.World.Atlas, book);

        Quest QuestOf(int id)
        {
            Assert.True(_play.Tables.Quests.TryGetQuest(id, out var quest));

            return quest;
        }

        QuestAutomation Of(int id)
        {
            return planner.AutomationOf(QuestOf(id));
        }

        Assert.Equal(QuestAutomation.Automatic, Of(TestPlay.ZoneQuestId));
        Assert.Equal(QuestAutomation.Partial, Of(TestPlay.NoticeQuestId));
        Assert.Equal(QuestAutomation.Manual, Of(TestPlay.SoulsQuestId));

        // Placed by the guide alone, and by the dungeon whose boss it asks for.
        Assert.Equal(QuestAutomation.Partial, Of(TestPlay.GuidedQuestId));
        Assert.True(planner.NeedsGuide(QuestOf(TestPlay.GuidedQuestId)));
        Assert.Equal(QuestAutomation.Manual, new QuestPlanner(_play.Tables.Quests, _play.World.Atlas) { UsesGuide = false }.AutomationOf(QuestOf(TestPlay.GuidedQuestId)));
        Assert.Equal(QuestAutomation.Partial, Of(TestPlay.BeastQuestId));
        Assert.Equal(QuestAutomation.Partial, Of(TestPlay.CraftQuestId));

        // Without the guide, a monster that lives nowhere is sought where the step's other objective is met, if it has one.
        Assert.Equal(QuestAutomation.Manual, new QuestPlanner(_play.Tables.Quests, _play.World.Atlas) { UsesGuide = false }.AutomationOf(QuestOf(TestPlay.BeastQuestId)));
        Assert.Equal(QuestAutomation.Partial, new QuestPlanner(_play.Tables.Quests, _play.World.Atlas) { UsesGuide = false }.AutomationOf(QuestOf(TestPlay.NearQuestId)));
        Assert.Equal(QuestAutomation.Manual, new QuestPlanner(_play.Tables.Quests, _play.World.Atlas) { UsesGuide = false }.AutomationOf(QuestOf(TestPlay.BossQuestId)));
        Assert.Equal(QuestAutomation.Partial, new QuestPlanner(_play.Tables.Quests, _play.World.Atlas, null, _play.Tables.Dungeons) { UsesGuide = false }.AutomationOf(QuestOf(TestPlay.BossQuestId)));

        // Shown once, a step is a sure one.
        book.Learn(new QuestLesson(TestPlay.GuidedObjectiveId, TestPlay.InsideMapId, 0, 0, []));
        Assert.Equal(QuestAutomation.Automatic, Of(TestPlay.GuidedQuestId));
        Assert.Equal([TestPlay.SubAreaId], planner.LairsOf(TestPlay.LarvaId));
        Assert.Empty(new QuestPlanner(dungeon.Tables.Quests, dungeon.World.Atlas, null, dungeon.Tables.Dungeons).LairsOf(TestPlay.LarvaId));
    }

    [Fact]
    public void EachNoticeMeasuredStartsAQuestOfItsOwn()
    {
        Assert.Equal(47, WantedNotice.Measured.Count);
        Assert.Equal(47, WantedNotice.Measured.Select(notice => notice.QuestId).Distinct().Count());
        Assert.Equal(47, WantedNotice.Measured.Select(notice => (notice.MapId, notice.ElementId)).Distinct().Count());
    }

    [Theory]
    [InlineData(12, 20, 101_450_241)]
    [InlineData(12, 21, 101_451_265)]
    [InlineData(3, 19, 101_451_265)]
    [InlineData(3, 20, 101_452_289)]
    [InlineData(6, 21, 101_453_313)]
    [InlineData(9, 22, 101_450_241)]
    public void TheHallToPrayInIsTheSeasons(int month, int day, long hall)
    {
        Assert.Contains(hall, AlmanaxTemple.HallsOf(new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void ThePreviewCountsTheQuestsByWhatTheBotDoesOfThem()
    {
        var planner = new QuestPlanner(_play.Tables.Quests, _play.World.Atlas);
        var preview = QuestsModule.Preview(new QuestSettings { Categories = [TestPlay.QuestZoneId] }, _play.Tables.Quests, planner);

        Assert.Equal([1L, 0L, 1L], preview.Figures.Select(figure => figure.Value.Values[0].Id));
    }

    // D750: the bags hold the offering, which the owner protects: the keeper is not spoken to again, and the bot says why.
    [Fact]
    public async Task AnOfferingTheOwnerProtectsIsNotGiven()
    {
        var temple = TestPlay.Information(301, TestPlay.InsideMapId);

        temple.Actors.Add(new Actor { Id = KeeperActorId, Disposition = new ActorDisposition { CellId = 330 }, Information = new ActorInformation { Roleplay = new RoleplayActor { Npc = new NpcActor { NpcId = AlmanaxTemple.KeeperNpcId } } } });

        var (connection, bot) = await InsideAsync(temple);

        _play.Guard.Use([new StockRule(StockRuleKind.Protect, TestPlay.Ash, 0, 0, 0, 0, StockUse.Other, null, DateTimeOffset.UnixEpoch)]);
        connection.Server(new ObjectAddedEvent { Object = Ashes(3) });
        await bot.ProcessedAsync();

        var activity = Activity(new QuestSettings { Mode = QuestMode.Almanax });
        var run = bot.StartActivity(activity);

        await TestWalks.SentAsync(_play, connection, 1);
        Asked(connection, KeeperActorId, Reply(6, (NpcReplyMark.StartsQuest, TestPlay.OfferingQuestId)));
        await TestWalks.SentAsync(_play, connection, 2);
        connection.Server(new QuestStartedEvent { QuestId = TestPlay.OfferingQuestId });
        connection.Server(Details(TestPlay.OfferingQuestId, 93, TestPlay.OfferingObjectiveId));
        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(_play.Time, run.Completion));
        Assert.Equal(2, connection.Sent.Count);
        Assert.Contains("protected by your rules", Warning(activity), StringComparison.Ordinal);
    }
}
