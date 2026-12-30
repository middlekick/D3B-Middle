using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Archmonsters;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Archmonsters;

/// <summary>The souls gathered for "L'éternelle moisson" (D710): what is sought, what is left and why, and the end once nothing can be done.</summary>
public sealed class OcreActivityTests : IAsyncDisposable
{
    private const long GroupId = -3;
    private const long OthersId = -4;
    private const int GroupCell = 412;
    private const int NearCell = 419;

    private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en");

    private readonly TestPlay _play = TestPlay.WithAnArchmonster();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static Actor Group(long id, int cell, params (int MonsterId, int Level)[] monsters)
    {
        var group = new MonsterGroup { Main = new GroupMonster { MonsterId = monsters[0].MonsterId, Grade = 1, Level = monsters[0].Level } };

        group.Others.AddRange(monsters.Skip(1).Select(monster => new GroupMonster { MonsterId = monster.MonsterId, Grade = 1, Level = monster.Level }));

        return new Actor
        {
            Id = id,
            Disposition = new ActorDisposition { CellId = cell },
            Information = new ActorInformation { Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = group } } },
        };
    }

    private static InventoryObject Carried(int itemId, int quantity = 1)
    {
        return new InventoryObject { Item = new ObjectItem { Uid = itemId, ItemId = itemId, Quantity = quantity }, Position = InventoryItem.NotWorn };
    }

    private OcreActivity Activity(Action<OcreSettings>? change = null)
    {
        var settings = new OcreSettings { UseBank = false, Heal = false };

        change?.Invoke(settings);

        return new OcreActivity(settings, _play.World, _play.Tables, new SoulHarvest(_play.Tables, _play.World.Atlas), new ArchmonsterSightings());
    }

    private async Task<(TestConnection Connection, BotActor Bot)> EnterAsync(InventoryObject[] carried, params Actor[] groups)
    {
        var (connection, bot) = await _play.EnterAsync(433);
        var bags = new InventoryContentEvent();
        var shown = new MapActorShownEvent();

        bags.Objects.AddRange(carried);
        shown.Actors.AddRange(groups);
        connection.Server(bags);
        connection.Server(shown);
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private static string[] Warnings(OcreActivity activity)
    {
        return [.. activity.Report!.Warnings.Select(warning => warning.Format.In(_english))];
    }

    [Fact]
    public async Task OnlyTheGroupHoldingAMissingArchmonsterIsAttackedWithAStoneWorn()
    {
        var (connection, bot) = await EnterAsync([Carried(9_686, 4)], Group(OthersId, NearCell, (TestPlay.LarvaId, 10)), Group(GroupId, GroupCell, (TestPlay.LarvaId, 14), (TestPlay.ArchmonsterId, 12)));
        var activity = Activity();
        var run = bot.StartActivity(activity);

        Assert.True(activity.CapturesSouls);
        Assert.Equal(new ObjectSetPositionRequest { Quantity = 4, Uid = 9_686, Position = InventoryItem.FightConsumable }, await TestWalks.SentAsync(_play, connection, 1));
        connection.Server(new ObjectMovementEvent { Uid = 9_686, Position = InventoryItem.FightConsumable });
        Assert.Equal(GroupCell, await TestWalks.WalkedAsync(_play, connection, 2));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await TestWalks.SentAsync(_play, connection, 3));

        // The guardian's dungeon is left first, and said: its key is not carried.
        Assert.Contains(Warnings(activity), warning => warning.Contains("neither its key", StringComparison.Ordinal));

        run.Stop();
        await run.Completion;
    }

    [Theory]
    [InlineData(9_686, 60, "no stone carried captures level")]
    [InlineData(9_690, 221, "its group goes up to level")]
    public async Task AGroupOutOfReachIsLeftWithItsReasonAndNeverAttacked(int stone, int level, string reason)
    {
        var (connection, bot) = await EnterAsync([Carried(stone)], Group(GroupId, GroupCell, (TestPlay.LarvaId, level), (TestPlay.ArchmonsterId, 12)));
        var activity = Activity(settings => settings.Souls = OcreSouls.Archmonsters);
        var run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => Warnings(activity).Any(warning => warning.Contains(reason, StringComparison.Ordinal)));
        Assert.DoesNotContain(connection.Sent, message => message is AttackMonsterRequest or ObjectSetPositionRequest);

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task WithNoStoneNorKeyNorPurchaseTheRunEndsWithItsReasonsRatherThanWander()
    {
        var (connection, bot) = await EnterAsync([], Group(GroupId, GroupCell, (TestPlay.ArchmonsterId, 12)));
        var activity = Activity();
        var run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => run.Completion.IsCompleted);

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
        Assert.Equal(2, Warnings(activity).Length);
        Assert.DoesNotContain(connection.Sent, message => message is AttackMonsterRequest or MapMovementRequest);
    }

    [Fact]
    public async Task ASoulHeldIsNotSoughtAgain()
    {
        var (_, bot) = await EnterAsync([Carried(9_686), Carried(TestPlay.SoulItemId)], Group(GroupId, GroupCell, (TestPlay.ArchmonsterId, 12)));
        var run = bot.StartActivity(Activity(settings => settings.Souls = OcreSouls.Archmonsters));

        await TestWalks.AdvanceUntilAsync(_play.Time, () => run.Completion.IsCompleted);
        Assert.Equal(ActivityOutcome.Done, await run.Completion);
    }

    [Fact]
    public async Task AnArchmonsterChosenIsSoughtThoughItsSoulIsHeld()
    {
        var (connection, bot) = await EnterAsync([Carried(9_686), Carried(TestPlay.SoulItemId)], Group(GroupId, GroupCell, (TestPlay.ArchmonsterId, 12)));
        var run = bot.StartActivity(Activity(settings => settings.Monsters = [TestPlay.ArchmonsterId]));

        Assert.IsType<ObjectSetPositionRequest>(await TestWalks.SentAsync(_play, connection, 1));

        // Captured once more: the copy asked for is had, and the run is over.
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = TestPlay.SoulItemId, Quantity = 2 } });
        await TestWalks.AdvanceUntilAsync(_play.Time, () => run.Completion.IsCompleted);
        Assert.Equal(ActivityOutcome.Done, await run.Completion);
    }

    [Fact]
    public async Task TheGuardiansDungeonComesFirstWithItsKeyAndAStoneThatCapturesItsBoss()
    {
        var (_, bot) = await EnterAsync([Carried(9_687), Carried(TestPlay.DungeonKeyId)], Group(GroupId, GroupCell, (TestPlay.ArchmonsterId, 12)));
        var activity = Activity();
        var run = bot.StartActivity(activity);

        await TestWalks.AdvanceUntilAsync(_play.Time, () => activity.Report!.Doing!.Format.In(_english).StartsWith("Capturing the guardian", StringComparison.Ordinal));
        Assert.Empty(Warnings(activity));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public void TheStonesTheSoulsAndTheKeysStayInTheBags()
    {
        var activity = Activity();

        Assert.All([9_687, TestPlay.SoulItemId, TestPlay.DungeonKeyId], item => Assert.True(activity.Keeps(new InventoryItem(1, item, 1, InventoryItem.NotWorn))));
        Assert.False(activity.Keeps(new InventoryItem(1, TestPlay.Ash, 1, InventoryItem.NotWorn)));
    }
}
