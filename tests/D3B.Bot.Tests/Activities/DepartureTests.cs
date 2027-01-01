using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.Activities;

/// <summary>What is looked at before an activity starts (D674).</summary>
public sealed class DepartureTests : IAsyncDisposable
{
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static InventoryObject Stack(int uid, int itemId)
    {
        return new InventoryObject { Item = new ObjectItem { Uid = uid, ItemId = itemId, Quantity = 1 }, Position = InventoryItem.NotWorn };
    }

    private async Task<BotActor> CarryingAsync(long kamas, params InventoryObject[] stacks)
    {
        var (connection, bot) = await _play.EnterAsync(300, TestPlay.MapId);
        var inventory = new InventoryContentEvent { Kamas = kamas };

        inventory.Objects.AddRange(stacks);
        connection.Server(inventory);
        await bot.ProcessedAsync();

        return bot;
    }

    private (string[] Problems, string[] Fine) Check(BotActor bot, string activityId, object settings)
    {
        var modules = new ServiceCollection();

        FightingModule.Register(modules);
        DungeonsModule.Register(modules);

        var definition = modules.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>().Single(activity => activity.Id == activityId);
        using var services = new ServiceCollection()
            .AddSingleton(_play.Tables)
            .AddSingleton(_play.World)
            .AddSingleton(_play.Maps)
            .AddSingleton(_play.Places)
            .AddSingleton(new GameReferences(_play.World.Atlas, _play.Tables.Jobs, _play.Tables.Items, _play.World.Graph, monsters: _play.Tables.Monsters))
            .AddSingleton<FightPreviews>()
            .AddLogging()
            .BuildServiceProvider();
        var english = CultureInfo.GetCultureInfo("en");
        var notes = Departure.Check(bot, definition, settings, services);

        // The problems come first.
        Assert.Equal(notes.OrderByDescending(note => note.IsProblem), notes);

        string[] Said(bool problem)
        {
            return [.. notes.Where(note => note.IsProblem == problem).Select(note => string.Format(english, note.Text.Format.In(english), [.. note.Text.Values.Select(value => (object)value.Id)]))];
        }

        return (Said(true), Said(false));
    }

    [Fact]
    public async Task ADungeonWithoutItsKeyIsSaidAndWithItNothingIs()
    {
        var settings = new DungeonSettings { Dungeons = [TestPlay.DungeonId], UseZaaps = false };
        var bot = await CarryingAsync(50_000);

        Assert.Contains(Check(bot, DungeonsModule.ActivityId, settings).Problems, problem => problem.Contains($"“{TestPlay.DungeonKeyId}” is missing", StringComparison.Ordinal));

        var carrying = await CarryingAsync(50_000, Stack(1, TestPlay.DungeonKeyId));

        Assert.DoesNotContain(Check(carrying, DungeonsModule.ActivityId, settings).Problems, problem => problem.Contains("is missing", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFollowersKeyIsMissingUnlessItsLeaderCarriesOneToSpare()
    {
        var settings = new DungeonSettings { Dungeons = [TestPlay.DungeonId] };
        using var services = new ServiceCollection().AddSingleton(_play.Tables).BuildServiceProvider();
        var (_, follower) = await _play.EnterAsync(301, TestPlay.MapId, TestPlay.Account with { Id = 8 }, 80_001, "Follower");
        var english = CultureInfo.GetCultureInfo("en");

        // One key opens the door for the leader alone.
        var leader = await CarryingAsync(5_000, Stack(1, TestPlay.DungeonKeyId));

        Assert.Contains(Departure.CheckFollowers(leader, [follower], settings, services)[follower.Key], note => note.IsProblem && note.Text.Format.In(english).Contains("is missing", StringComparison.Ordinal));

        leader = await CarryingAsync(5_000, Stack(1, TestPlay.DungeonKeyId), Stack(2, TestPlay.DungeonKeyId));

        var given = Assert.Single(Departure.CheckFollowers(leader, [follower], settings, services)[follower.Key]);

        Assert.Equal((false, "{0}: the leader carries a key for it"), (given.IsProblem, given.Text.Format.In(english)));

        // A profile of another kind asks for no key.
        Assert.Empty(Departure.CheckFollowers(leader, [follower], new FightSettings(), services)[follower.Key]);
    }

    [Fact]
    public async Task FewKamasAreAProblemOnlyWhereTheZaapsAreTaken()
    {
        var bot = await CarryingAsync(120);

        Assert.Contains(Check(bot, FightingModule.ActivityId, new FightSettings { UseZaaps = true }).Problems, problem => problem.StartsWith("Only 120 kamas", StringComparison.Ordinal));
        Assert.DoesNotContain(Check(bot, FightingModule.ActivityId, new FightSettings { UseZaaps = false }).Problems, problem => problem.Contains("kamas", StringComparison.Ordinal));

        var rich = await CarryingAsync(5_000);

        Assert.Contains("5000 kamas for the zaaps", Check(rich, FightingModule.ActivityId, new FightSettings { UseZaaps = true }).Fine);
    }

    [Fact]
    public async Task CapturingSoulsAsksForAStone()
    {
        var bot = await CarryingAsync(5_000);

        Assert.Contains(Check(bot, FightingModule.ActivityId, new FightSettings { CaptureSouls = true }).Problems, problem => problem.Contains("no soul stone", StringComparison.Ordinal));

        var carrying = await CarryingAsync(5_000, Stack(1, SoulCapture.Stones.Keys.First()));

        Assert.Contains("Soul stone on the character", Check(carrying, FightingModule.ActivityId, new FightSettings { CaptureSouls = true }).Fine);
    }

    [Fact]
    public async Task TheZoneTheCharacterStandsInIsReached()
    {
        var bot = await CarryingAsync(5_000);

        Assert.Contains("The zone can be reached from here", Check(bot, FightingModule.ActivityId, new FightSettings { Place = FightPlace.Chosen, SubAreas = [TestPlay.SubAreaId] }).Fine);
    }
}
