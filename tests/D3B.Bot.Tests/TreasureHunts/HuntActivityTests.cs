using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.TreasureHunts;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.TreasureHunts;

/// <summary>The treasure hunts (D661), played against a server that walks the character where it asks and answers the hunt's requests as the hunt of 2026-12-29 was.</summary>
public sealed class HuntActivityTests : IAsyncDisposable
{
    private const int North = 6;
    private const int East = 0;
    private const int PhorreurNpcId = 2_669;
    private const int ChestUid = 77;
    private const int StartReplyId = 82_198;
    private const int EndReplyId = 82_196;

    // The hunts of the test's world are taken from the tree of its first map.
    private static readonly HuntOffice _office = new(TestPlay.MapId, TestPlay.TreeElementId, TestPlay.TreeSkillId, TestPlay.WayNpcId, [StartReplyId, EndReplyId]);

    private readonly ClueBook _clues = new();
    private readonly TestPlay _play;
    private readonly List<IMessage> _seen = [];
    private TestConnection _connection = null!;
    private int _answered;

    // Whether the Phorreur stands on the map north.
    private bool _phorreur;

    // What the server answers the hunt's own requests, in turn.
    private readonly Queue<Action> _answers = [];

    public HuntActivityTests()
    {
        _play = new TestPlay([new ClueLearner(_clues)]);
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static TreasureHuntStep Clue(int clueId, int direction = North)
    {
        return new TreasureHuntStep { Clue = new TreasureHuntClueStep { Direction = (ActorDirection)direction, ClueId = clueId } };
    }

    private static TreasureHuntEvent Stage(int tries, TreasureHuntStep step, params long[] flags)
    {
        return new TreasureHuntEvent
        {
            StepCount = 1,
            TriesLeft = tries,
            StageCount = 2,
            StartMapId = TestPlay.MapId,
            Steps = { step },
            Flags = { flags.Select(map => new TreasureHuntFlag { MapId = map }) },
        };
    }

    private static TreasureHuntEvent Chest(int tries)
    {
        return new TreasureHuntEvent { TriesLeft = tries, StageCount = 2, Stage = 1, StartMapId = TestPlay.NorthMapId, Steps = { new TreasureHuntStep { Fight = new TreasureHuntFightStep() } } };
    }

    private static string Said(GameText text)
    {
        var english = CultureInfo.GetCultureInfo("en");

        return string.Format(english, text.Format.In(english), [.. text.Values.Select(value => (object)(value.Text ?? value.Id.ToString(english)))]);
    }

    private static string SaidCount(GameText text)
    {
        var english = CultureInfo.GetCultureInfo("en");

        return string.Format(english, (text.Count is 1 ? text.Format : text.Many!).In(english), text.Count);
    }

    private HuntActivity Activity(int hunts = 1)
    {
        return new HuntActivity(new HuntSettings { Hunts = hunts }, _play.World, _play.Tables, _clues, _office);
    }

    private async Task<BotActor> EnterAsync(TreasureHuntEvent? hunt = null)
    {
        (_connection, var bot) = await _play.EnterAsync(300);

        if (hunt is not null)
            _connection.Server(hunt);

        await bot.ProcessedAsync();

        return bot;
    }

    private void Dug(TreasureHuntEvent hunt, TreasureHuntDigResult result)
    {
        _connection.Server(hunt);
        _connection.Server(new TreasureHuntDigEvent { Result = result });
    }

    // Measured: the chest and the hunt's end come before the fight's, then the map, where the chest was dug or at the zaap.
    private void Fought(bool won)
    {
        _connection.Server(new ContextDestroyEvent());
        _connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });

        if (won)
        {
            _connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = ChestUid, ItemId = TestPlay.HuntChest, Quantity = 1 }, Position = InventoryItem.NotWorn } });
            _connection.Server(new TreasureHuntEndedEvent());
            _connection.Server(new TreasureHuntDigEvent { Result = TreasureHuntDigResult.Finished });
        }
        else
        {
            Dug(Chest(3), TreasureHuntDigResult.Lost);
        }

        _connection.Server(new FightEndEvent { Results = { new FightResult { Fighter = new FightResultFighter { FighterId = TestPlay.CharacterId }, Outcome = won ? FightOutcome.Won : FightOutcome.Lost } } });
        _connection.Server(new ContextDestroyEvent());
        _connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Roleplay });
        Arrive(won ? TestPlay.NorthMapId : TestPlay.MapId);
    }

    private void Arrive(long mapId)
    {
        var information = TestPlay.Information(300, mapId);

        if (_phorreur && mapId is TestPlay.NorthMapId)
            information.Actors.Add(new Actor { Id = -1, Disposition = new ActorDisposition { CellId = 210 }, Information = new ActorInformation { Roleplay = new RoleplayActor { Phorreur = PhorreurNpcId } } });

        _connection.Server(new MapCurrentEvent { MapId = mapId });
        _connection.Client(new MapInformationRequest { MapId = (int)mapId });
        _connection.Server(information);
    }

    // Answers what D3B sends until a condition holds, the clock moving meanwhile.
    private async Task PlayUntilAsync(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Polling.Deadline;

        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Never came: {what}. Seen: {string.Join(", ", _seen.Select(message => message.Descriptor.Name))}");

            if (_connection.Sent.Count > _answered)
                await AnswerAsync(_connection.Sent[_answered++]);
            else
                _play.Time.Advance(TimeSpan.FromMilliseconds(200));

            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    private async Task AnswerAsync(IMessage request)
    {
        switch (request)
        {
            case MapMovementRequest walk:
                var end = await TestWalks.WalkedAsync(_play, _connection, _answered);

                if (walk.MapId is TestPlay.MapId && end is TestPlay.NorthActionCell)
                    Arrive(TestPlay.NorthMapId);

                break;
            case MapChangeRequest change:
                Arrive(change.MapId);
                break;
            case InteractiveUseRequest:
                _connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.TreeElementId, SkillId = TestPlay.TreeSkillId, ActorId = TestPlay.CharacterId });
                _seen.Add(request);
                _answers.Dequeue()();
                break;
            case ObjectUseRequest use:
                _connection.Server(new ObjectDeletedEvent { Uid = use.Uid });
                _connection.Server(new InventoryWeightEvent { Weight = 1, MaxWeight = 1_000 });
                _seen.Add(request);
                break;
            default:
                _seen.Add(request);
                _answers.Dequeue()();
                break;
        }
    }

    [Fact]
    public async Task AHuntIsTakenItsClueFlaggedOnTheFirstMapDrawnWithItTheStageDugTheChestBeatenAndOpened()
    {
        var bot = await EnterAsync();
        var activity = Activity();

        _answers.Enqueue(() => _connection.Server(Stage(4, Clue(TestPlay.CandleClueId))));
        _answers.Enqueue(() => _connection.Server(Stage(4, Clue(TestPlay.CandleClueId), TestPlay.NorthMapId)));
        _answers.Enqueue(() => Dug(Chest(4), TreasureHuntDigResult.StageFound));
        _answers.Enqueue(() => Fought(won: true));

        var run = bot.StartActivity(activity);

        await PlayUntilAsync(() => run.Completion.IsCompleted, "the hunt's end");

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
        Assert.Equal(
            [
                new InteractiveUseRequest { ElementId = TestPlay.TreeElementId, SkillInstanceId = TestPlay.TreeInstanceId },
                new TreasureHuntFlagRequest(),
                new TreasureHuntDigRequest(),
                new TreasureHuntDigRequest(),
                new ObjectUseRequest { Uid = ChestUid },
            ],
            _seen);
        Assert.Equal(["1 hunt finished", "1 flag put", "0 clues left to you", "0 chest fights lost"], activity.Report!.Counts.Select(count => SaidCount(count.Text)));
        Assert.True(_clues.IsOn(TestPlay.CandleClueId, TestPlay.NorthMapId));
    }

    [Fact]
    public async Task AClueWhoseGraphicIsNotKnownIsAskedOfThePlayerWhoseFlagTheBotGoesOnFrom()
    {
        var bot = await EnterAsync(Stage(4, Clue(TestPlay.UnknownClueId, East)));
        var activity = Activity();
        var run = bot.StartActivity(activity);

        await PlayUntilAsync(() => Said(activity.Report!.Doing).StartsWith("Your turn", StringComparison.Ordinal), "the clue asked");
        Assert.StartsWith($"Your turn: find “55001”, → from {TestPlay.MapId}, 10 maps at most", Said(activity.Report!.Doing), StringComparison.Ordinal);
        Assert.Empty(_connection.Sent);

        // The player flagged it a map north of where the bot stands: the bot digs there.
        _answers.Enqueue(() => Dug(Chest(4), TreasureHuntDigResult.StageFound));
        _connection.Server(Stage(4, Clue(TestPlay.UnknownClueId, East), TestPlay.NorthMapId));
        await PlayUntilAsync(() => _seen.Count is 1, "the dig");

        Assert.IsType<TreasureHuntDigRequest>(_seen[0]);
        Assert.Equal(TestPlay.NorthMapId, bot.State.MapId);
        Assert.True(_clues.IsOn(TestPlay.UnknownClueId, TestPlay.NorthMapId));
        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AClueFoundOnAMapBeforeIsFlaggedThereAgain()
    {
        _clues.Remember(TestPlay.UnknownClueId, TestPlay.NorthMapId);

        var bot = await EnterAsync(Stage(4, Clue(TestPlay.UnknownClueId)));

        _answers.Enqueue(() => { });

        var run = bot.StartActivity(Activity());

        await PlayUntilAsync(() => _seen.Count is 1, "the flag");
        Assert.IsType<TreasureHuntFlagRequest>(_seen[0]);
        Assert.Equal(TestPlay.NorthMapId, bot.State.MapId);
        run.Stop();
        await run.Completion;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APhorreurIsWalkedToMapByMapAndAskedOfThePlayerWhenNoneStandsAhead(bool stands)
    {
        _phorreur = stands;

        var step = new TreasureHuntStep { Phorreur = new TreasureHuntPhorreurStep { Direction = (ActorDirection)North, NpcId = PhorreurNpcId } };
        var bot = await EnterAsync(Stage(4, step));
        var activity = Activity();

        _answers.Enqueue(() => { });

        var run = bot.StartActivity(activity);

        await PlayUntilAsync(() => _seen.Count is 1 || Said(activity.Report!.Doing).StartsWith("Your turn", StringComparison.Ordinal), "the Phorreur's end");
        Assert.Equal(stands ? 1 : 0, _seen.Count);
        Assert.Equal(TestPlay.NorthMapId, bot.State.MapId);
        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task AStageDugInVainIsDugAgainOnlyOnceThePlayerChangedItsFlags()
    {
        var clue = Clue(TestPlay.CandleClueId);
        var bot = await EnterAsync(Stage(4, clue, TestPlay.NorthMapId));
        var activity = Activity();

        _answers.Enqueue(() => Dug(Stage(3, clue, TestPlay.NorthMapId), TreasureHuntDigResult.Lost));
        _answers.Enqueue(() => Dug(Chest(3), TreasureHuntDigResult.StageFound));

        var run = bot.StartActivity(activity);

        await PlayUntilAsync(() => Said(activity.Report!.Doing).Contains("3 tries left", StringComparison.Ordinal), "the wrong flag said");

        // The player takes the wrong flag away: the bot, which put it, does not put it back.
        _connection.Server(Stage(3, clue));
        await bot.ProcessedAsync();

        for (var i = 0; i < 40; i++)
        {
            _play.Time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        Assert.Equal(_answered, _connection.Sent.Count);
        Assert.Single(_seen);

        _connection.Server(Stage(3, clue, TestPlay.MapId));
        await PlayUntilAsync(() => _seen.Count is 2, "the second dig");
        Assert.IsType<TreasureHuntDigRequest>(_seen[1]);
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task ALostChestIsWalkedBackToAndDugAgain()
    {
        var bot = await EnterAsync(Chest(4));
        var activity = Activity();

        _answers.Enqueue(() => Fought(won: false));
        _answers.Enqueue(() => Fought(won: true));

        var run = bot.StartActivity(activity);

        await PlayUntilAsync(() => run.Completion.IsCompleted, "the hunt's end");

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
        Assert.Equal(["TreasureHuntDigRequest", "TreasureHuntDigRequest", "ObjectUseRequest"], _seen.Select(message => message.Descriptor.Name));
        Assert.Equal("1 chest fight lost", SaidCount(activity.Report!.Counts[^1].Text));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithNoHuntOfferedTheDailyQuestIsAskedThenTheActivityEndsSayingSo(bool offered)
    {
        (_connection, var bot) = await _play.EnterAsync(300);

        var information = TestPlay.Information(300);

        information.InteractiveElements.Clear();
        information.InteractiveElements.Add(TestPlay.Tree(enabled: false));
        information.Actors.Add(new Actor { Id = TestPlay.WayActorId, Disposition = new ActorDisposition { CellId = 302 }, Information = new ActorInformation { Roleplay = new RoleplayActor { Npc = new NpcActor { NpcId = TestPlay.WayNpcId } } } });
        _connection.Server(information);
        await bot.ProcessedAsync();

        // The NPC talked to, a question comes with the reply that starts the quest, or without it once the day's is done.
        _answers.Enqueue(() =>
        {
            _connection.Server(new NpcDialogCreationEvent { MapId = TestPlay.MapId, NpcActorId = TestPlay.WayActorId });
            _connection.Server(new NpcDialogQuestionEvent { MessageId = 1, Replies = { new NpcReply { ReplyId = offered ? StartReplyId : TestPlay.StayReplyId } } });
        });
        _answers.Enqueue(() =>
        {
            if (offered)
                _connection.Server(new InteractiveElementUpdatedEvent { Element = TestPlay.Tree(enabled: true) });

            _connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });
        });
        _answers.Enqueue(() => _connection.Server(Stage(4, Clue(TestPlay.UnknownClueId))));

        var run = bot.StartActivity(Activity());

        await PlayUntilAsync(() => run.Completion.IsCompleted || bot.State.Hunt is not null, "a hunt, or the end");

        if (offered)
        {
            Assert.Equal(["NpcActionRequest", "NpcDialogReplyRequest", "InteractiveUseRequest"], _seen.Select(message => message.Descriptor.Name));
            run.Stop();
            await run.Completion;
        }
        else
        {
            Assert.Equal(ActivityOutcome.Failed, await run.Completion);
            Assert.StartsWith("No hunt can be taken", Said(Assert.IsType<ActivityException>(run.Failure).Reason!), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OnlyTheMapsStraightAheadInTheSameWorldAreSought()
    {
        var lines = new HuntLines(_play.World.Atlas);

        Assert.Equal([TestPlay.NorthMapId], Assert.Single(lines.Ahead(TestPlay.MapId, North)));
        Assert.Equal([TestPlay.EastMapId], Assert.Single(lines.Ahead(TestPlay.MapId, East)));
        Assert.Empty(lines.Ahead(TestPlay.MapId, 4));
        Assert.Empty(lines.Ahead(TestPlay.MapId, 1));
        Assert.Empty(lines.Ahead(TestPlay.InsideMapId, North));
    }
}
