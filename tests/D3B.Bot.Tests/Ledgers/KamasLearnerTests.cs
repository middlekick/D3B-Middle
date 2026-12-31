using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Ledgers;

/// <summary>What moved a purse, told by what comes around it, as the captures order it (D741).</summary>
public sealed class KamasLearnerTests : IAsyncDisposable
{
    private const int Offer = 1_790;
    private const long Partner = 77;

    private readonly KamasBook _book = new();
    private readonly List<KamasOperation> _noted = [];
    private readonly TestPlay _play;

    public KamasLearnerTests()
    {
        _play = new TestPlay([new KamasLearner(_book, key => _play!.Bots.TryGet(key, out var bot) ? bot : null, TimeProvider.System)]);
        _book.Noted += _noted.Add;
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static TextInformationEvent Text(int id, params object[] parameters)
    {
        return new TextInformationEvent { TextId = id, Type = TextInformationType.Message, Parameters = { parameters.Select(parameter => parameter.ToString()) } };
    }

    private static FightEndEvent Won(long kamas)
    {
        return new FightEndEvent { Results = { new FightResult { Fighter = new FightResultFighter { FighterId = TestPlay.CharacterId }, Loot = new FightLoot { Kamas = kamas } } } };
    }

    private async Task<TestConnection> EnteredAsync(long kamas = 1_000)
    {
        var (connection, bot) = await _play.EnterAsync(301);

        connection.Server(new InventoryContentEvent { Kamas = kamas, Objects = { new InventoryObject { Item = new ObjectItem { Uid = 5, ItemId = TestPlay.Ash, Quantity = 10 }, Position = InventoryItem.NotWorn } } });
        await bot.ProcessedAsync();

        return connection;
    }

    private (KamasNature, long, long?)[] Noted()
    {
        return [.. _noted.Select(operation => (operation.Nature, operation.Amount, operation.Purse))];
    }

    [Fact]
    public async Task TheFightsAreCountedAsTheyEndAndTheNextPurseAddsOnlyTheRest()
    {
        var connection = await EnteredAsync();

        connection.Server(Won(40));
        connection.Server(Won(0));
        connection.Server(Won(60));
        connection.Client(new AuctionSellRequest { Uid = 5, Quantity = 10, Price = 500 });
        connection.Server(new KamasUpdateEvent { Kamas = 1_090 });

        // The same content sent again moves nothing.
        connection.Server(new KamasUpdateEvent { Kamas = 1_090 });

        Assert.Equal([(KamasNature.Opening, 0, 1_000), (KamasNature.Fight, 40, 1_040), (KamasNature.Fight, 60, 1_100), (KamasNature.SaleTax, -10, 1_090)], Noted());
        Assert.Equal((TestPlay.Ash, 10), (_noted[^1].ItemId, _noted[^1].Quantity));
        Assert.Equal(4, _noted.Select(operation => operation.Key).Distinct().Count());
    }

    [Fact]
    public async Task ASaleIsToldByItsTextAndLeavesThePurseAlone()
    {
        var connection = await EnteredAsync();

        connection.Server(Text(65, 500, TestPlay.Ash, TestPlay.Ash, 10));

        // Two lots alike sold at once are two sales: the bank held as many in the captures.
        connection.Server(Text(65, 500, TestPlay.Ash, TestPlay.Ash, 10));
        connection.Server(new KamasUpdateEvent { Kamas = 1_000 });

        Assert.Equal([(KamasNature.Sale, 500L, (long?)null), (KamasNature.Sale, 500, null)], Noted().Skip(1));
        Assert.Equal((TestPlay.Ash, 10), (_noted[1].ItemId, _noted[1].Quantity));
    }

    [Fact]
    public async Task APurchaseAQuestARewardAndABankAreToldApart()
    {
        var connection = await EnteredAsync();

        connection.Server(new AuctionOffersEvent { ItemId = TestPlay.Ash, Offers = { new AuctionOffersEvent.Types.Offer { Uid = Offer, Prices = { 0, 80 } } } });
        connection.Client(new AuctionBuyRequest { Uid = Offer, Price = 80, Quantity = 10 });
        connection.Server(new KamasUpdateEvent { Kamas = 920 });
        connection.Server(new AuctionBoughtEvent { Uid = Offer, IsBought = true });
        connection.Server(new AuctionSaleOpenedEvent { House = new AuctionHouse() });
        connection.Server(new KamasUpdateEvent { Kamas = 915 });
        connection.Server(new KamasUpdateEvent { Kamas = 920 });
        connection.Server(new QuestFinishedEvent { QuestId = 3 });
        connection.Server(new KamasUpdateEvent { Kamas = 1_120 });
        connection.Server(Text(45, 200));
        connection.Server(new KamasUpdateEvent { Kamas = 7_400 });
        connection.Server(Text(45, 6_280));
        connection.Client(new ExchangeKamasRequest { Quantity = -7_000 });
        connection.Server(new KamasUpdateEvent { Kamas = 400 });

        Assert.Equal([(KamasNature.Purchase, -80, 920), (KamasNature.SaleTax, -5, 915), (KamasNature.Unexplained, 5, 920), (KamasNature.Quest, 200, 1_120), (KamasNature.Reward, 6_280, 7_400), (KamasNature.Storage, -7_000, 400)], Noted().Skip(1));
        Assert.Equal(TestPlay.Ash, _noted[1].ItemId);
    }

    [Fact]
    public async Task WhatNothingTellsStaysUnexplained()
    {
        var connection = await EnteredAsync();

        // Not the price asked, then nothing at all.
        connection.Client(new AuctionBuyRequest { Uid = Offer, Price = 80, Quantity = 10 });
        connection.Server(new KamasUpdateEvent { Kamas = 990 });
        connection.Server(Text(45, 7));
        connection.Close();

        Assert.Equal((KamasNature.Unexplained, -10, 990), Assert.Single(Noted().Skip(1)));
    }

    [Fact]
    public async Task AnExchangeSaysWithWhom()
    {
        var connection = await EnteredAsync();

        connection.Server(new ExchangeRequestedEvent { Type = ExchangeType.Player, SourceId = Partner, TargetId = TestPlay.CharacterId });
        connection.Server(new KamasUpdateEvent { Kamas = 600 });
        connection.Server(new ExchangeLeaveEvent());

        Assert.Equal((KamasNature.Exchange, -400, Partner), (_noted[^1].Nature, _noted[^1].Amount, _noted[^1].PartnerId));
    }

    [Theory]
    [InlineData(920, KamasNature.Purchase, false)]
    [InlineData(700, KamasNature.Away, true)]
    public async Task APurchaseCutBeforeItsAnswerIsToldByTheNextPurse(long kamas, KamasNature nature, bool isSeen)
    {
        var connection = await EnteredAsync();

        connection.Client(new AuctionBuyRequest { Uid = Offer, Price = 80, Quantity = 10 });
        connection.Close();
        await EnteredAsync(kamas);

        Assert.Equal((nature, kamas - 1_000, isSeen), (_noted[^1].Nature, _noted[^1].Amount, _noted[^1].IsSeen));
    }

    [Fact]
    public async Task APurseEndsAtItsOpeningPlusWhatWasNoted()
    {
        var connection = await EnteredAsync();

        connection.Server(Won(40));
        connection.Client(new NpcDialogReplyRequest { ReplyId = 1 });
        connection.Server(new KamasUpdateEvent { Kamas = 1_000 });
        connection.Server(Text(65, 500, TestPlay.Ash, TestPlay.Ash, 10));
        connection.Server(new KamasUpdateEvent { Kamas = 1_234 });
        connection.Close();
        await EnteredAsync(900);

        Assert.Equal(900, 1_000 + _noted.Where(operation => operation.Purse is not null).Sum(operation => operation.Amount));
        Assert.Equal(900, _book.PurseOf(TestPlay.Key));
    }

    // D754: the game's own history, opened by the player: each sale at its own time, a lot come back worth nothing.
    [Fact]
    public async Task TheGamesHistoryTellsEachSaleAtItsTime()
    {
        var connection = await EnteredAsync();
        var sold = new AuctionHistoryEntry { Price = 500, HappenedAt = "2026-12-30T10:00:00.123456Z", HouseId = 1_262, Item = new AuctionHistoryItem { ItemId = TestPlay.Ash, Quantity = 10 } };

        connection.Server(new AuctionHistoryEvent { Entries = { sold, sold, new AuctionHistoryEntry(sold) { Kind = AuctionHistoryKind.Unsold }, new AuctionHistoryEntry(sold) { HappenedAt = "?" } } });

        Assert.Equal([(KamasNature.Sale, 500L, (long?)null), (KamasNature.Sale, 500, null), (KamasNature.Unsold, 0, null)], Noted().Skip(1));
        Assert.All(_noted.Skip(1), operation => Assert.True(operation.IsRecalled));
        Assert.Equal(3, _noted.Skip(1).Select(operation => operation.Key).Distinct().Count());
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero), _noted[1].At, TimeSpan.FromSeconds(1));
    }
}
