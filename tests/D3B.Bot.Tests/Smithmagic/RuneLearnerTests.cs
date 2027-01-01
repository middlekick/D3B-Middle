using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Microsoft.Extensions.Logging.Abstractions;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>What is noted of the runes put by hand (D815): the answers are a craft's, whose shape the captures gave; no capture holds a rune's.</summary>
public sealed class RuneLearnerTests : IAsyncDisposable
{
    private const int Server = 401;
    private const int Uid = 5;
    private const int RuneUid = 1_523;

    private readonly TestPlay _play;
    private readonly RuneLog _runes = new();
    private readonly PriceBook _prices = new();

    public RuneLearnerTests()
    {
        _play = new TestPlay([new RuneLearner(_runes, _prices, () => _play!.Tables, TimeProvider.System, NullLogger<RuneLearner>.Instance)]);
        _prices.Learn(new DateOnly(2027, 1, 1), new Dictionary<int, long> { [TestPlay.VitalityRune] = 10 }.ToFrozenDictionary(), Server);
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
    }

    private static ObjectItem Amulet(int vitality, int action, int uid = Uid)
    {
        return new ObjectItem { Uid = uid, ItemId = TestPlay.Amulet, Quantity = 1, Effects = { new ObjectEffect { EffectId = TestPlay.VitalityEffect, Value = vitality }, new ObjectEffect { EffectId = TestPlay.ActionPointEffect, Value = action } } };
    }

    private static CraftResultEvent Answer(ObjectItem item, CraftResult result = CraftResult.Success)
    {
        return new CraftResultEvent { Result = result, Crafted = new CraftResultEvent.Types.CraftedObject { Item = item, Pool = CraftResultEvent.Types.MagicPool.Loss, Power = 2.5f } };
    }

    private async Task<TestConnection> HoldingAsync()
    {
        var (connection, _) = await _play.EnterAsync(301, TestPlay.MapId, TestPlay.Account with { ServerId = Server });

        connection.Server(new InventoryContentEvent
        {
            Objects =
            {
                new InventoryObject { Item = Amulet(45, 1), Position = InventoryItem.NotWorn },
                new InventoryObject { Item = new ObjectItem { Uid = RuneUid, ItemId = TestPlay.VitalityRune, Quantity = 10 }, Position = InventoryItem.NotWorn },
            },
        });

        return connection;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EachAnswerIsOneRuneWhetherTheyLeaveTheBagsOneByOneOrAllAtOnce(bool isOneByOne)
    {
        var connection = await HoldingAsync();

        for (var i = 0; i < 3; i++)
        {
            if (isOneByOne || i is 0)
                connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = RuneUid, Quantity = isOneByOne ? 9 - i : 7 } });

            connection.Server(Answer(i is 1 ? Amulet(40, 0) : Amulet(50, i is 0 ? 1 : 0), i is 1 ? CraftResult.Failed : CraftResult.Success));
        }

        Assert.Equal([(50, 1), (40, 0), (50, 0)], _runes.All.Select(rune => (rune.After[TestPlay.VitalityEffect], rune.After.GetValueOrDefault(TestPlay.ActionPointEffect))));
        Assert.Equal([TestPlay.VitalityRune, TestPlay.VitalityRune, TestPlay.VitalityRune], _runes.All.Select(rune => rune.RuneId));
        Assert.Equal(30, _runes.All.Sum(rune => rune.Price));
        Assert.Equal([(TestPlay.VitalityEffect, -10), (TestPlay.ActionPointEffect, -1)], _runes.All[1].Changes().OrderBy(line => line.Change));
        Assert.Equal((Server, TestPlay.Amulet, Uid, 2, 2.5), (_runes.All[0].ServerId, _runes.All[0].ItemId, _runes.All[0].Uid, _runes.All[0].Pool, _runes.All[0].Power));
    }

    [Fact]
    public async Task ACraftIsNoRuneNorIsARefusal()
    {
        var connection = await HoldingAsync();

        // An amulet made anew, then one that joins the first while no rune left, then a refusal.
        connection.Server(Answer(Amulet(50, 1, 77)));
        connection.Server(Answer(Amulet(55, 1)));
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = RuneUid, Quantity = 9 } });
        connection.Server(Answer(Amulet(55, 1), CraftResult.Forbidden));

        // The lumberjack's workshop puts no rune.
        connection.Server(new CraftStartedEvent { SkillId = TestPlay.CraftSkill });
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = RuneUid, Quantity = 8 } });
        connection.Server(Answer(Amulet(60, 1)));

        Assert.Empty(_runes.All);

        // Left and back, what the amulet last had is what it had before.
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(new ObjectDeletedEvent { Uid = RuneUid });
        connection.Server(Answer(Amulet(65, 1)));

        Assert.Equal((60, 65), (Assert.Single(_runes.All).Before[TestPlay.VitalityEffect], _runes.All[0].After[TestPlay.VitalityEffect]));
    }
}
