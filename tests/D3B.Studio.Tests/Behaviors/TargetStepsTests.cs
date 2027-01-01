using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using D3B.Studio.Behaviors;
using D3B.Studio.Targets;
using Microsoft.Extensions.DependencyInjection;
using static D3B.Studio.Tests.Behaviors.TestBehaviors;

namespace D3B.Studio.Tests.Behaviors;

/// <summary>A result asked for, played as a list of steps that ends by itself at the right number (D824).</summary>
public sealed class TargetStepsTests : IAsyncDisposable
{
    private static readonly TimeSpan _second = TimeSpan.FromSeconds(5);

    private readonly TestBehaviors _behaviors = new();

    public ValueTask DisposeAsync()
    {
        return _behaviors.DisposeAsync();
    }

    private static void Carries(TestConnection connection, int ash, long kamas = 0)
    {
        connection.Server(new InventoryContentEvent
        {
            Kamas = kamas,
            Objects = { new InventoryObject { Item = new ObjectItem { Uid = 12, ItemId = TestPlay.Ash, Quantity = ash }, Position = 63 } },
        });
    }

    private async Task<string> EndlessAsync()
    {
        var behavior = await _behaviors.Assets.SaveAsync(Behavior(new BehaviorState("main", "Main") { Actions = Chain(Node("plain", PlainActivityId)) }) with { Name = "endless" }, TestContext.Current.CancellationToken);

        return (await _behaviors.Assets.SaveAsync(ProfileOf(behavior), TestContext.Current.CancellationToken)).Id;
    }

    private async Task<ActivityRun> StartAsync(BotActor bot, Target target, int left)
    {
        var playable = target with { Way = TargetWay.Profile, Profile = await EndlessAsync() };
        var start = _behaviors.Starter.Start(bot, TargetSteps.Of(playable, "Ash", left, _behaviors.Services.GetRequiredService<ActivityCatalog>()));

        Assert.Empty(start.Problems);
        Assert.Null(start.Failure);

        return start.Run!;
    }

    [Fact]
    public async Task ATargetEndsByItselfOnceTheAmountIsThereTheBankCounted()
    {
        var (connection, bot) = await _behaviors.Play.EnterAsync(300);

        _behaviors.Services.GetRequiredService<BankLedger>().Remember(bot.Key.AccountId, new Dictionary<int, long> { [TestPlay.Ash] = 400 }, _behaviors.Play.Time.GetUtcNow());
        Carries(connection, 40);
        await bot.ProcessedAsync();

        var run = await StartAsync(bot, new Target("a", TargetKind.Item, TestPlay.Ash, 500), 60);

        var later = _behaviors.Play.Time.GetUtcNow() + TimeSpan.FromMinutes(3);

        await _behaviors.Play.AdvanceUntilAsync(() => _behaviors.Play.Time.GetUtcNow() >= later, _second);
        Assert.False(run.IsOver);

        Carries(connection, 100);
        await bot.ProcessedAsync();
        await _behaviors.Play.AdvanceUntilAsync(() => run.IsOver, _second);

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
    }

    [Fact]
    public async Task ATargetReachedAlreadyPlaysNothingOfWhatBringsIt()
    {
        var (connection, bot) = await _behaviors.Play.EnterAsync(300);

        Carries(connection, 0, 900);
        await bot.ProcessedAsync();

        var run = await StartAsync(bot, new Target("a", TargetKind.Kamas, 0, 900), 0);

        await _behaviors.Play.AdvanceUntilAsync(() => run.IsOver, _second);

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
        Assert.Empty(bot.Journal.All().OfType<D3B.Bot.Journal.NoteEntry>());
    }

    [Fact]
    public async Task AStockAlreadyInTheBagsIsOnlyTakenToTheBank()
    {
        var (connection, bot) = await _behaviors.Play.EnterAsync(396, TestPlay.InsideMapId);

        Carries(connection, 40);
        await bot.ProcessedAsync();

        var run = await StartAsync(bot, new Target("a", TargetKind.Stock, TestPlay.Ash, 30), 0);

        Assert.IsType<NpcActionRequest>(await TestWalks.SentAsync(_behaviors.Play, connection, 1));

        connection.Server(new NpcDialogCreationEvent { MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.BankerActorId });
        connection.Server(new NpcDialogQuestionEvent { MessageId = 48_366, Replies = { new NpcReply { ReplyId = TestPlay.ChestReplyId } } });
        await bot.ProcessedAsync();
        Assert.IsType<NpcDialogReplyRequest>(await TestWalks.SentAsync(_behaviors.Play, connection, 2));

        connection.Server(new DialogLeaveEvent { Type = DialogType.Npc });
        connection.Server(new ExchangeStartedWithStorageEvent { Type = ExchangeType.Storage, MaxSlots = int.MaxValue });
        connection.Server(new StorageContentEvent());
        await bot.ProcessedAsync();
        Assert.Equal(new ExchangeTransferFromInventoryRequest { Uids = { 12 } }, await TestWalks.SentAsync(_behaviors.Play, connection, 3));

        connection.Server(new ObjectsDeletedEvent { Uids = { 12 } });
        connection.Server(new StorageObjectsUpdateEvent());
        connection.Server(new InventoryWeightEvent { Weight = 700, MaxWeight = 7_590 });
        await bot.ProcessedAsync();
        Assert.IsType<DialogLeaveRequest>(await TestWalks.SentAsync(_behaviors.Play, connection, 4));

        connection.Server(new ExchangeLeaveEvent { Type = DialogType.Storage });
        await bot.ProcessedAsync();

        // By short steps: a jump of the clock could reach the answer's deadline before the bot took up the answer.
        await _behaviors.Play.AdvanceUntilAsync(() => run.IsOver, TimeSpan.FromMilliseconds(100));

        Assert.True(await run.Completion is ActivityOutcome.Done, string.Join('\n', bot.Journal.All().TakeLast(3)));
    }
}
