using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>What is noted of an item crushed, whoever crushes it (D718).</summary>
public sealed class CrushLearnerTests : IAsyncDisposable
{
    private const int Uid = 5;
    private const int Server = 401;

    private readonly CrushBook _book = new();
    private readonly PriceBook _prices = new();
    private readonly TestPlay _play;

    public CrushLearnerTests()
    {
        _play = new TestPlay([new CrushLearner(_book, _prices, () => _play!.Tables, new FakeTimeProvider(), NullLogger<CrushLearner>.Instance)]);
        _prices.Learn(new DateOnly(2026, 12, 31), new Dictionary<int, long> { [TestPlay.VitalityRune] = 10, [TestPlay.ActionPointRune] = 9_000, [TestPlay.Amulet] = 50 }.ToFrozenDictionary(), Server);
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static ObjectItem Amulet(int quantity = 1)
    {
        return new ObjectItem { Uid = Uid, ItemId = TestPlay.Amulet, Quantity = quantity, Effects = { new ObjectEffect { EffectId = TestPlay.VitalityEffect, Value = 45 }, new ObjectEffect { EffectId = TestPlay.ActionPointEffect, Value = 1 }, new ObjectEffect { EffectId = TestPlay.PenaltyEffect, Value = 7 } } };
    }

    private static CrushResultEvent Result(float bonus, params (int, int, int)[] runes)
    {
        var item = new CrushResultEvent.Types.CrushedItem { Uid = Uid, LeastBonus = bonus, MostBonus = bonus };

        item.Runes.AddRange(runes.Select(rune => new CrushResultEvent.Types.CrushedItem.Types.CrushedRune { Value1 = rune.Item1, Value2 = rune.Item2, Value3 = rune.Item3 }));

        return new CrushResultEvent { Items = { item } };
    }

    private static ObjectAddedEvent Rune(int itemId, int quantity)
    {
        return new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 1_000 + itemId, ItemId = itemId, Quantity = quantity }, Position = InventoryItem.NotWorn } };
    }

    private async Task<TestConnection> HoldingAsync(int quantity = 1)
    {
        var (connection, _) = await _play.EnterAsync(301, TestPlay.MapId, TestPlay.Account with { ServerId = Server });

        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = Amulet(quantity), Position = InventoryItem.NotWorn } } });

        return connection;
    }

    // Its lines weigh 109, so 1.09 in runes at 100 %: one of 1 is near it, whether the server says 1 or 100 for it.
    [Theory]
    [InlineData(1.5f, false)]
    [InlineData(150f, false)]
    [InlineData(1.5f, true)]
    public async Task AnItemCrushedIsNotedWithItsLinesItsCoefficientAndItsRunesWhateverComesFirst(float said, bool bagsFirst)
    {
        var connection = await HoldingAsync();
        var result = Result(said, (3, TestPlay.VitalityRune, 1));

        if (!bagsFirst)
            connection.Server(result);

        connection.Server(new ObjectDeletedEvent { Uid = Uid });
        connection.Server(Rune(TestPlay.VitalityRune, 1));
        connection.Server(new InventoryWeightEvent());

        if (bagsFirst)
            connection.Server(result);

        connection.Server(new ExchangeLeaveEvent());

        var crush = Assert.Single(_book.All);

        Assert.Equal((Server, TestPlay.Amulet, 1, 1), (crush.ServerId, crush.ItemId, crush.Level, crush.Count));
        Assert.Equal(150, crush.Percent!.Value, 3);
        Assert.Equal((TestPlay.VitalityRune, 1), (Assert.Single(crush.Runes).Key, crush.Runes[TestPlay.VitalityRune]));
        Assert.Equal((45, 1, 7), (crush.Lines[TestPlay.VitalityEffect], crush.Lines[TestPlay.ActionPointEffect], crush.Lines[TestPlay.PenaltyEffect]));
        Assert.Equal((10, 50, -40), (crush.Worth, crush.Price, crush.Gain));
    }

    [Fact]
    public async Task ACoefficientTheRunesDoNotTellIsUnknownThenReadOnceAnotherTellsIt()
    {
        var connection = await HoldingAsync(3);

        // Five hundred of them for one amulet fits neither reading of 1.
        connection.Server(Result(1, (TestPlay.VitalityRune, 500, 0)));
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = Uid, Quantity = 2 } });
        connection.Server(new InventoryWeightEvent());
        connection.Server(Result(1, (TestPlay.VitalityRune, 1, 0)));
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = Uid, Quantity = 1 } });
        connection.Server(new InventoryWeightEvent());

        Assert.Equal([null, 100], _book.All.Select(crush => crush.Percent));
        Assert.Equal([500, 1], _book.All.Select(crush => crush.Runes[TestPlay.VitalityRune]));
    }

    [Fact]
    public async Task AnAnswerThatCannotBeReadIsNotGuessed()
    {
        var connection = await HoldingAsync();

        // Two numbers beside the rune's id, and no rune came to say which counts them.
        connection.Server(Result(1, (3, TestPlay.VitalityRune, 7)));
        connection.Server(new ObjectDeletedEvent { Uid = Uid });
        connection.Server(new InventoryWeightEvent());

        // No number is a rune.
        connection.Server(Result(1, (3, 4, 7)));
        connection.Server(new ExchangeLeaveEvent());

        Assert.Empty(_book.All);
    }
}
