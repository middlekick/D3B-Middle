using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Fighting;

/// <summary>The hunt for the monsters the achievements still ask for (D644): the server asked, the groups holding one attacked, the end once none is left.</summary>
public sealed class FightForAchievementsTests : IAsyncDisposable
{
    private const long LarvaeId = -3;
    private const long OthersId = -4;
    private const int GroupCell = 412;

    private readonly TestPlay _play = new();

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

    [Fact]
    public async Task AFinishedAchievementAsksForNothing()
    {
        var (connection, bot) = await _play.EnterAsync(GroupCell);

        connection.Server(new AchievementListEvent { Finished = { new FinishedAchievement { AchievementId = TestPlay.AchievementId } } });
        await bot.ProcessedAsync();

        Assert.Equal(ActivityOutcome.Done, await bot.StartActivity(Activity()).Completion);
    }
}
