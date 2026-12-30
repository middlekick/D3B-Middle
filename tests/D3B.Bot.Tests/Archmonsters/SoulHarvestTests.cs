using D3B.Bot.Archmonsters;
using D3B.Bot.Characters;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Archmonsters;

/// <summary>Where a character is with the souls "L'éternelle moisson" asks for (D709), and what is noted of the archmonsters seen (D710).</summary>
public sealed class SoulHarvestTests : IAsyncDisposable
{
    private readonly TestPlay _play = TestPlay.WithAnArchmonster();

    private SoulHarvest Harvest => new(_play.Tables, _play.World.Atlas);

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static ActiveQuest Moisson(int step, params int[] objectives)
    {
        var quest = new ActiveQuest { QuestId = SoulHarvest.QuestId, Step = new QuestStep { StepId = step } };

        quest.Step.Objectives.AddRange(objectives.Select(id => new QuestStepObjective { ObjectiveId = id, Active = true }));

        return quest;
    }

    private static InventoryObject Carried(int itemId, int quantity, params int[] souls)
    {
        var item = new ObjectItem { Uid = 60 + itemId, ItemId = itemId, Quantity = quantity };

        item.Effects.AddRange(souls.Select(monster => new ObjectEffect { Soul = new ObjectSoul { MonsterId = monster } }));

        return new InventoryObject { Item = item, Position = InventoryItem.NotWorn };
    }

    [Fact]
    public void TheQuestsSoulsComeStepByStepWithWhereEachIsCaptured()
    {
        var harvest = Harvest;

        Assert.Equal(2, harvest.Stages);
        Assert.Equal([TestPlay.MuldoId, TestPlay.ArchmonsterId], harvest.Targets.Select(target => target.MonsterId));

        var guardian = harvest.Find(TestPlay.MuldoId)!;
        var archmonster = harvest.Find(TestPlay.ArchmonsterId)!;

        Assert.Equal((true, 1, TestPlay.DungeonId, 62), (guardian.IsGuardian, guardian.Stage, guardian.DungeonId, guardian.MostLevel));
        Assert.Equal((false, 2, 0), (archmonster.IsGuardian, archmonster.Stage, archmonster.DungeonId));
        Assert.Equal([TestPlay.SubAreaId], archmonster.SubAreas);
        Assert.Null(harvest.Find(TestPlay.LarvaId));
    }

    [Fact]
    public async Task ASoulIsReadFromItsOwnItemAndFromWhatAStoneHolds()
    {
        // One item holds the souls of guardians beaten together, as the royal jellies'.
        var (connection, bot) = await _play.EnterAsync(300);

        connection.Server(new InventoryContentEvent { Objects = { Carried(TestPlay.SoulItemId, 2), Carried(TestPlay.SharedSoulItemId, 1), Carried(7_010, 1, TestPlay.MuldoId, TestPlay.ArchmonsterId) } });
        await bot.ProcessedAsync();

        Assert.Equal(new Dictionary<int, long> { [TestPlay.ArchmonsterId] = 3, [TestPlay.MuldoId] = 2, [TestPlay.LarvaId] = 1 }, Harvest.InBags(bot.State));
    }

    [Fact]
    public async Task ASoulIsMissingHeldThenGivenAsTheQuestsStepsGo()
    {
        var harvest = Harvest;
        var (connection, bot) = await _play.EnterAsync(300);
        var guardian = harvest.Find(TestPlay.MuldoId)!;
        var archmonster = harvest.Find(TestPlay.ArchmonsterId)!;

        SoulStanding[] Standings()
        {
            var held = harvest.Held(bot.State, null);

            return [harvest.StandingOf(guardian, bot.State, held), harvest.StandingOf(archmonster, bot.State, held)];
        }

        Assert.Equal([SoulStanding.Missing, SoulStanding.Missing], Standings());

        connection.Server(new InventoryContentEvent { Objects = { Carried(TestPlay.SoulItemId, 1) } });
        connection.Server(new QuestListEvent { Active = { Moisson(TestPlay.ArchmonsterStepId, TestPlay.ArchmonsterSoulObjectiveId) } });
        await bot.ProcessedAsync();
        Assert.Equal([SoulStanding.Given, SoulStanding.Held], Standings());

        connection.Server(new QuestListEvent { Finished = { new FinishedQuest { QuestId = SoulHarvest.QuestId, Times = 1 } } });
        await bot.ProcessedAsync();
        Assert.Equal([SoulStanding.Given, SoulStanding.Given], Standings());
    }

    [Fact]
    public async Task AnArchmonsterAMapShowsIsNotedWithWhereAndWhen()
    {
        var sightings = new ArchmonsterSightings();
        TestPlay? shown = null;

        await using var play = new TestPlay([new ArchmonsterLearner(sightings, () => shown!.Tables.Monsters, TimeProvider.System)]);
        shown = play;

        var (connection, bot) = await play.EnterAsync(300);
        var group = new MonsterGroup { Main = new GroupMonster { MonsterId = TestPlay.LarvaId, Grade = 1, Level = 30 }, Others = { new GroupMonster { MonsterId = TestPlay.ArchmonsterId, Grade = 1, Level = 12 } } };

        connection.Server(new MapActorShownEvent { Actors = { new Actor { Id = -3, Disposition = new ActorDisposition { CellId = 412 }, Information = new ActorInformation { Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = group } } } } } });
        await bot.ProcessedAsync();

        var seen = sightings.LastOf(TestPlay.ArchmonsterId)!;

        Assert.Equal((TestPlay.MapId, 30, 2), (seen.MapId, seen.GroupLevel, seen.GroupSize));
        Assert.Null(sightings.LastOf(TestPlay.LarvaId));

        // What the database kept of an earlier run does not hide what was seen since.
        sightings.Remember(seen with { MapId = 1, At = seen.At.AddDays(-1) });
        Assert.Equal(TestPlay.MapId, sightings.LastOf(TestPlay.ArchmonsterId)!.MapId);
    }
}
