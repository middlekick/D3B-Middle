using D3B.Bot.Breeding;
using D3B.Bot.Characters;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Mounts;
using D3B.Protocol.Game;
using Microsoft.Extensions.Time.Testing;
using GameMount = D3B.Protocol.Game.Mount;

namespace D3B.Bot.Tests.Breeding;

/// <summary>What is noted of a stable and its paddocks, whoever opens them (D723).</summary>
public sealed class BreedingLearnerTests : IAsyncDisposable
{
    private const int Server = 401;

    private readonly BreedingBook _book = new();
    private readonly FakeTimeProvider _time = new();
    private readonly TestPlay _play;

    public BreedingLearnerTests()
    {
        _play = new TestPlay([new BreedingLearner(_book, _time, () => _play!.Tables.Mounts)]);
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static GameMount Mount(int love = 0, bool isSterile = false)
    {
        return new GameMount
        {
            // The server names it by its ride, not by its item: 36 of 36 on two captures (D730).
            RideId = 1,
            Level = 12,
            IsMale = true,
            IsSterile = isSterile,
            Serenity = -40,
            Gauges = { new GameMount.Types.MountGauge { Kind = MountGaugeKind.Stamina, Value = 7 }, new GameMount.Types.MountGauge { Kind = MountGaugeKind.Love, Value = love } },
        };
    }

    private static ObjectItem Item(int uid, int state)
    {
        return new ObjectItem
        {
            Uid = uid,
            ItemId = TestPlay.WildMount,
            Quantity = 1,
            Effects = { new ObjectEffect { EffectId = 3_829, Value = 1 }, new ObjectEffect { EffectId = 3_831, Value = -7 }, new ObjectEffect { EffectId = 3_833, Value = 1 }, new ObjectEffect { EffectId = 3_834, Value = 2 }, new ObjectEffect { EffectId = 3_835, Value = 3 }, new ObjectEffect { EffectId = state } },
        };
    }

    private static PaddockOpenResponse Opened(params (string Id, GameMount Mount)[] mounts)
    {
        var paddock = new Paddock { Active = { PaddockGaugeKind.DragoButt } };

        foreach (var (id, mount) in mounts)
            paddock.Mounts.Add(id, mount);

        return new PaddockOpenResponse { Success = new PaddockOpenResponse.Types.Success { Paddock = paddock } };
    }

    private async Task<TestConnection> EnteredAsync()
    {
        return (await _play.EnterAsync(301, TestPlay.MapId, TestPlay.Account with { ServerId = Server })).Connection;
    }

    private Stable Known()
    {
        return _book.Of(TestPlay.Account.Id)!;
    }

    [Fact]
    public async Task TheStableIsReadWithHowManyEachPaddockHolds()
    {
        var connection = await EnteredAsync();

        connection.Server(new StableInformationResponse { Information = new StableInformation { Mounts = { ["a"] = Mount(love: 9) }, Paddocks = { [2] = 5 } } });

        Assert.Equal(new OwnedMount("a", TestPlay.WildMount, 12, true, false, false, 9, 0, 7, -40, Stable.Place), Known().Mounts["a"]);
        Assert.Equal((Server, _time.GetUtcNow()), (Known().ServerId, Known().At));
        Assert.Equal((null, 5), (Known().Paddocks[2].At, Known().Paddocks[2].Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APaddockIsKnownByItsElementWhicheverComesFirst(bool numberFirst)
    {
        var connection = await EnteredAsync();
        var number = new PaddockOpenedBySkillEvent { PaddockId = 3 };

        if (numberFirst)
            connection.Server(number);

        connection.Server(Opened(("a", Mount())));

        if (!numberFirst)
            connection.Server(number);

        Assert.Equal(3, Known().Mounts["a"].Paddock);
        Assert.Equal([PaddockGauge.DragoButt], Known().Paddocks[3].Active);

        // What it holds then replaces what it held.
        connection.Server(new PaddockUpdateEvent { Paddock = new Paddock { Mounts = { ["b"] = Mount() } } });

        Assert.Equal(("b", 3), Assert.Single(Known().Mounts.Values.Select(mount => (mount.Id, mount.Paddock))));
    }

    [Fact]
    public async Task ABirthAddsTheYoungAndSaysTheParentsBred()
    {
        var connection = await EnteredAsync();

        connection.Client(new PaddockOpenRequest { PaddockIndex = 1 });
        connection.Server(Opened(("a", Mount())));
        connection.Server(new MountBreedingResponse { Success = new MountBreedingResponse.Types.Success { Young = { ["c"] = Mount() }, Updated = { ["a"] = Mount(isSterile: true) } } });

        Assert.Equal((true, 1), (Known().Mounts["a"].IsSterile, Known().Mounts["a"].Paddock));
        Assert.Equal(Stable.Place, Known().Mounts["c"].Paddock);
    }

    // The owner's bank: its mounts are items that say their state by their effects.
    [Fact]
    public async Task MountsThatAreItemsAreReadInTheBagsAndTheBank()
    {
        var connection = await EnteredAsync();

        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = Item(1, 3_830), Position = InventoryItem.NotWorn }, new InventoryObject { Item = new ObjectItem { Uid = 9, ItemId = TestPlay.Bread, Quantity = 1 }, Position = InventoryItem.NotWorn } } });
        connection.Server(new ExchangeStartedWithStorageEvent { Type = ExchangeType.Storage });
        connection.Server(new StorageContentEvent { Objects = { new InventoryObject { Item = Item(2, 3_832) }, new InventoryObject { Item = Item(3, 3_836) } } });

        Assert.Equal(new OwnedMount("item 1", TestPlay.WildMount, 0, true, false, false, 1, 2, 3, -7, Stable.Bags), Known().Mounts["item 1"]);
        Assert.Equal((true, false, Stable.Bank), (Known().Mounts["item 2"].IsSterile, Known().Mounts["item 2"].IsSenile, Known().Mounts["item 2"].Paddock));
        Assert.Equal((false, true), (Known().Mounts["item 3"].IsSterile, Known().Mounts["item 3"].IsSenile));

        connection.Server(new ObjectDeletedEvent { Uid = 1 });
        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = Item(4, 3_830), Position = InventoryItem.NotWorn } });
        connection.Server(new StorageContentEvent());

        Assert.Equal("item 4", Assert.Single(Known().Mounts).Key);
    }

    [Fact]
    public void AnotherServersMountsAreNotMixedWithThese()
    {
        _book.Note(7, 1, known => known.With(Stable.Place, [BreedingPlannerTests.Owned("a", TestPlay.WildMount)], isWhole: true));
        _book.Note(7, 2, known => known.With(Stable.Place, [BreedingPlannerTests.Owned("b", TestPlay.WildMount)], isWhole: true));

        Assert.Equal(["b"], _book.Of(7)!.Mounts.Keys);
    }
}
