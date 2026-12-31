using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Stocks;

public sealed class StockGuardTests
{
    private static StockRule Rule(StockRuleKind kind, int itemId, long quantity = 0, StockUse use = StockUse.Other, string? profile = null, int id = 0)
    {
        return new StockRule(kind, itemId, 0, 0, 0, quantity, use, profile, DateTimeOffset.UnixEpoch) { Id = id };
    }

    private static async Task<CharacterState> CarryingAsync(TestPlay play, int quantity)
    {
        var (connection, bot) = await play.EnterAsync(301, TestPlay.InsideMapId);

        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = new ObjectItem { Uid = 1, ItemId = TestPlay.Ash, Quantity = quantity }, Position = InventoryItem.NotWorn } } });
        await bot.ProcessedAsync();

        return bot.State;
    }

    [Fact]
    public async Task WhatNoRuleNamesIsFree()
    {
        await using var play = new TestPlay();
        var state = await CarryingAsync(play, 100);

        play.Guard.Use([Rule(StockRuleKind.Protect, TestPlay.Chestnut)]);

        Assert.Equal(long.MaxValue, play.Guard.Spare(state, TestPlay.Ash, StockUse.Sale, null));
        Assert.Equal(0, play.Guard.Spare(state, TestPlay.Chestnut, StockUse.Sale, null));
    }

    [Fact]
    public async Task AWholeTypeIsProtectedOnItsServerAndForItsCharacterOnly()
    {
        await using var play = new TestPlay();
        var state = await CarryingAsync(play, 100);
        var type = new StockRule(StockRuleKind.Protect, 0, TestPlay.WoodType, state.ServerId, state.Key.CharacterId, 0, StockUse.Other, null, DateTimeOffset.UnixEpoch);

        play.Guard.Use([type]);
        Assert.True(play.Guard.IsProtected(state, TestPlay.Ash));

        play.Guard.Use([type with { ServerId = state.ServerId + 1 }, type with { CharacterId = state.Key.CharacterId + 1 }]);
        Assert.False(play.Guard.IsProtected(state, TestPlay.Ash));
    }

    // 100 held: 30 for the crafts first, 50 for the quests, 15 whatever happens. 5 are free, to whoever asks.
    [Theory]
    [InlineData(StockUse.Sale, null, 5)]
    [InlineData(StockUse.Craft, null, 35)]
    [InlineData(StockUse.Quest, null, 55)]
    public async Task EachUseHasItsReservationAndWhatIsAboveTheRest(StockUse use, string? profile, long spare)
    {
        await using var play = new TestPlay();
        var state = await CarryingAsync(play, 100);

        play.Guard.Use([Rule(StockRuleKind.Keep, TestPlay.Ash, 15, id: 3), Rule(StockRuleKind.Reserve, TestPlay.Ash, 50, StockUse.Quest, id: 2), Rule(StockRuleKind.Reserve, TestPlay.Ash, 30, StockUse.Craft, id: 1)]);

        Assert.Equal(spare, play.Guard.Spare(state, TestPlay.Ash, use, profile));
    }

    // Two profiles want the same resource, and there is not enough: the first of the owner's order is served first.
    [Fact]
    public async Task OfTwoProfilesTheFirstIsServedFirst()
    {
        await using var play = new TestPlay();
        var state = await CarryingAsync(play, 40);

        play.Guard.Use([Rule(StockRuleKind.Reserve, TestPlay.Ash, 30, StockUse.Craft, "Bows", 1), Rule(StockRuleKind.Reserve, TestPlay.Ash, 30, StockUse.Craft, "Shields", 2)]);

        Assert.Equal(30, play.Guard.Spare(state, TestPlay.Ash, StockUse.Craft, "Bows"));
        Assert.Equal(10, play.Guard.Spare(state, TestPlay.Ash, StockUse.Craft, "Shields"));
        Assert.Equal(0, play.Guard.Spare(state, TestPlay.Ash, StockUse.Craft, "Boots"));
    }

    // The bank of another account counts, the guild's chest never, and a place not seen for a week neither.
    [Fact]
    public async Task WhatIsHeldIsCountedOnTheWholeServer()
    {
        await using var play = new TestPlay();
        var state = await CarryingAsync(play, 10);
        var now = play.Time.GetUtcNow();
        var held = new Dictionary<int, long> { [TestPlay.Ash] = 100 }.ToFrozenDictionary();

        play.Stocks.Remember(
            [
                new KnownStock(new StockKey(StockPlace.Bank, 7, state.ServerId), held, null, now),
                new KnownStock(new StockKey(StockPlace.HavenBag, 7, state.ServerId), held, null, now - TimeSpan.FromDays(8)),
                new KnownStock(new StockKey(StockPlace.GuildChest, 7, state.ServerId), held, null, now),
                new KnownStock(new StockKey(StockPlace.Bank, 7, state.ServerId + 1), held, null, now),
            ],
            []);

        Assert.Equal(110, play.Guard.Owned(state, TestPlay.Ash));
    }
}
