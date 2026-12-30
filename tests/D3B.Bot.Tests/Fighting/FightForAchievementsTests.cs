using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Journal;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Monsters;
using D3B.Data.World;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Fighting;

/// <summary>The hunt for the monsters the achievements still ask for (D644): the server asked, the groups holding one attacked, the end once none is left.</summary>
public sealed class FightForAchievementsTests : IAsyncDisposable
{
    private const long LarvaeId = -3;
    private const long OthersId = -4;
    private const int GroupCell = 412;

    private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en");

    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static Actor Group(long id, int cell, int monsterId)
    {
        return new Actor
        {
            Id = id,
            Disposition = new ActorDisposition { CellId = cell },
            Information = new ActorInformation { Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = new MonsterGroup { Main = new GroupMonster { MonsterId = monsterId, Grade = 1, Level = 10 } } } } },
        };
    }

    private static AchievementObjectiveProgress Objective(int id, bool met)
    {
        // As measured: the value is sent, even at 0, while the objective is not met, and left out once it is.
        return met ? new AchievementObjectiveProgress { ObjectiveId = id, Target = 1 } : new AchievementObjectiveProgress { ObjectiveId = id, Target = 1, Value = 0 };
    }

    private static AchievementCategoryEvent Progress(bool larvaMet, bool archmonsterMet)
    {
        return new AchievementCategoryEvent
        {
            Achievements =
            {
                new AchievementProgress
                {
                    AchievementId = TestPlay.AchievementId,
                    Objectives = { Objective(TestPlay.LarvaObjectiveId, larvaMet), Objective(TestPlay.ArchmonsterObjectiveId, archmonsterMet), Objective(TestPlay.LevelObjectiveId, false) },
                },
            },
        };
    }

    private FightActivity Activity()
    {
        // A challenge must be won: a profile that plays for none plays then for all it can.
        return new FightActivity(new FightSettings { Mode = FightMode.Achievements, Challenges = ChallengePlay.None, Heal = false }, _play.World, _play.Tables);
    }

    [Fact]
    public async Task TheGroupHoldingAMissingMonsterIsAttackedRatherThanANearerOne()
    {
        var (connection, bot) = await _play.EnterAsync(GroupCell);

        connection.Server(new MapActorShownEvent { Actors = { Group(OthersId, GroupCell, TestPlay.MuldoId), Group(LarvaeId, GroupCell, TestPlay.LarvaId) } });
        await bot.ProcessedAsync();

        var activity = Activity();
        var run = bot.StartActivity(activity);

        Assert.Equal(new AchievementCategoryRequest { CategoryId = TestPlay.AchievementCategoryId }, await connection.SentAsync(1));
        connection.Server(Progress(larvaMet: false, archmonsterMet: false));

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = LarvaeId }, await connection.SentAsync(2));
        Assert.Equal(ChallengePlay.Hard, activity.Challenges);

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public async Task TheHuntEndsOnceTheMonstersLeftLiveNowhere()
    {
        var (connection, bot) = await _play.EnterAsync(GroupCell);
        var run = bot.StartActivity(Activity());

        Assert.IsType<AchievementCategoryRequest>(await connection.SentAsync(1));
        connection.Server(Progress(larvaMet: true, archmonsterMet: false));

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task TheDungeonOfAMonsterThatLivesNowhereElseIsRunWithItsKeyAndLeftWithoutOne(bool key, bool dungeons)
    {
        // D713: the sub-area is a dungeon's, whose guardian is the larva.
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(GroupCell);

        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = new ObjectItem { Uid = 60, ItemId = key ? TestPlay.DungeonKeyId : TestPlay.Ash, Quantity = 1 }, Position = InventoryItem.NotWorn } } });
        await bot.ProcessedAsync();

        var activity = new FightActivity(new FightSettings { Mode = FightMode.Achievements, Heal = false, AchievementDungeons = dungeons }, play.World, play.Tables);
        var run = bot.StartActivity(activity);

        Assert.IsType<AchievementCategoryRequest>(await connection.SentAsync(1));
        connection.Server(Progress(larvaMet: false, archmonsterMet: true));

        if (key && dungeons)
        {
            await TestWalks.AdvanceUntilAsync(play.Time, () => activity.Report!.Doing!.Format.In(_english).StartsWith("Running", StringComparison.Ordinal));
            Assert.Equal(52_013, Assert.Single(activity.Report!.Doing!.Values).Id);
            run.Stop();
            await run.Completion;

            return;
        }

        await TestWalks.AdvanceUntilAsync(play.Time, () => run.Completion.IsCompleted);
        Assert.Equal(ActivityOutcome.Done, await run.Completion);
        Assert.Equal(dungeons, bot.Journal.All().OfType<ActivityNoteEntry>().Any(entry => entry.Note.Format.In(_english).Contains("neither its key", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task APlaceThatShowsAHundredOtherMonstersIsNotGoneThroughForOneListedThere()
    {
        var (connection, bot) = await _play.EnterAsync(GroupCell);
        var shown = new MapActorShownEvent();

        shown.Actors.AddRange(Enumerable.Range(0, MonsterCensus.Enough).Select(index => Group(OthersId - index, GroupCell, TestPlay.MuldoId)));
        connection.Server(shown);
        await bot.ProcessedAsync();

        var run = bot.StartActivity(Activity());

        Assert.IsType<AchievementCategoryRequest>(await connection.SentAsync(1));
        connection.Server(Progress(larvaMet: false, archmonsterMet: false));

        Assert.Equal(ActivityOutcome.Done, await run.Completion);
    }

    [Fact]
    public async Task AGroupHoldingAMissingMonsterIsAttackedOnAMapOutsideThePlaceToo()
    {
        // The inside of a house is no map of the ground.
        var (connection, bot) = await _play.EnterAsync(GroupCell, TestPlay.InsideMapId);

        connection.Server(new MapActorShownEvent { Actors = { Group(LarvaeId, GroupCell, TestPlay.LarvaId) } });
        await bot.ProcessedAsync();

        var run = bot.StartActivity(Activity());

        Assert.IsType<AchievementCategoryRequest>(await connection.SentAsync(1));
        connection.Server(Progress(larvaMet: false, archmonsterMet: false));

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = LarvaeId }, await connection.SentAsync(2));

        run.Stop();
        await run.Completion;
    }

    [Fact]
    public void ThePlaceWhereMostMonstersAreSoughtComesBeforeTheOneThatListsTheMost()
    {
        const int road = 30;
        const int field = 31;
        int[] roads = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        int[] fields = [1, 2];
        var monsters = new MonsterCatalog(
            roads.Select(id => new Monster { Id = id, FirstGrade = id - 1, GradeCount = 1 }).ToArray(),
            roads.Select(_ => new MonsterGrade { Grade = 1, Level = 5 }).ToArray(),
            Array.Empty<MonsterSpell>(),
            Array.Empty<byte>(),
            Array.Empty<MonsterRatio>(),
            Array.Empty<MonsterRace>(),
            Array.Empty<MonsterRace>());
        MapPosition[] positions = [new(10, 0, 0, road, 1, 0, 0), new(11, 1, 0, field, 1, 0, 0)];
        var graph = new WorldGraph(positions.Select(position => new WorldVertex(position.MapId, 1)).ToArray(), Array.Empty<WorldEdge>(), Array.Empty<WorldTransition>(), Array.Empty<string>());
        var atlas = new WorldAtlas(
            positions,
            new[] { new SubArea(road, 0, 1, 1, SubArea.NoZaap, true, 0, 0, 0, roads.Length), new SubArea(field, 0, 1, 1, SubArea.NoZaap, true, 0, 0, roads.Length, fields.Length) },
            new[] { new Area(1, 0, 0) },
            Array.Empty<Waypoint>(),
            Array.Empty<int>(),
            (int[])[.. roads, .. fields]);
        var settings = new FightSettings { Mode = FightMode.Achievements, Monsters = [1, 2, 3] };

        Assert.Equal([field, road], HuntingGround.Rank(settings, atlas, graph, monsters, 12, subscribed: true).Select(place => place.SubAreaId));
        Assert.Equal([road], HuntingGround.Rank(settings, atlas, graph, monsters, 12, subscribed: true, (subArea, _) => subArea is field).Select(place => place.SubAreaId));
    }

    [Fact]
    public async Task AFinishedAchievementAsksForNothing()
    {
        var (connection, bot) = await _play.EnterAsync(GroupCell);

        connection.Server(new AchievementListEvent { Finished = { new FinishedAchievement { CharacterId = bot.State.Key.CharacterId, AchievementId = TestPlay.AchievementId } } });
        await bot.ProcessedAsync();

        Assert.Equal(ActivityOutcome.Done, await bot.StartActivity(Activity()).Completion);
    }
}
