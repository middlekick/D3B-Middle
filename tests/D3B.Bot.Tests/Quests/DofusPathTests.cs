using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Achievements;

namespace D3B.Bot.Tests.Quests;

public sealed class DofusPathTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static DofusPath PathOf(TestPlay play, CharacterState? state, int itemId = TestPlay.DofusItemId)
    {
        var source = play.Tables.Dofus.Sources.ToArray().Single(source => source.ItemId == itemId);

        return DofusPath.Of(play.Tables, new QuestPlanner(play.Tables.Quests, play.World.Atlas, null, play.Tables.Dungeons), source, state, _now);
    }

    private static CharacterState Character()
    {
        return CharacterState.Chosen(TestPlay.Key, TestPlay.Chosen().Success.Character);
    }

    [Fact]
    public async Task ADofusAsksForItsQuestsEachBehindThoseItWaitsFor()
    {
        await using var play = TestPlay.WithAnOpenSubArea();

        var path = PathOf(play, null);

        // Of two quests that meet the second objective, the one the bot does.
        Assert.Equal([TestPlay.ZoneQuestId, TestPlay.NextQuestId, TestPlay.FreeQuestId, TestPlay.CraftQuestId, TestPlay.AskingQuestId, 0], path.Steps.Select(step => step.QuestId));
        Assert.Equal([false, true, true, true, true, true], path.Steps.Select(step => step.IsAsked));
        Assert.Equal(QuestAutomation.Manual, path.Steps[^1].Automation);
        Assert.Equal([TestPlay.ZoneQuestId, TestPlay.NextQuestId, TestPlay.FreeQuestId, TestPlay.CraftQuestId, TestPlay.AskingQuestId], path.QuestsLeft);
        Assert.Equal(0, path.DoneCount);
        Assert.True(path.Time > TimeSpan.Zero);
    }

    [Fact]
    public async Task ItGoesOnWhereTheCharacterStopped()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var state = Character() with
        {
            FinishedQuests = [TestPlay.ZoneQuestId, TestPlay.NextQuestId],
            Quests = ImmutableSortedDictionary<int, QuestProgress>.Empty.Add(TestPlay.FreeQuestId, new QuestProgress(null, [])),
        };

        var path = PathOf(play, state);

        // What was done before a quest done still shows.
        Assert.Equal([TestPlay.ZoneQuestId, TestPlay.NextQuestId], path.Steps.Where(step => step.IsDone).Select(step => step.QuestId));
        Assert.Equal(TestPlay.FreeQuestId, Assert.Single(path.Steps, step => step.IsUnderWay).QuestId);
        Assert.Equal([TestPlay.FreeQuestId, TestPlay.CraftQuestId, TestPlay.AskingQuestId], path.QuestsLeft);
        Assert.True(path.Time < PathOf(play, null).Time);
    }

    [Fact]
    public async Task AFinishedAchievementLeavesNothingToDo()
    {
        await using var play = TestPlay.WithAnOpenSubArea();

        var path = PathOf(play, Character() with { FinishedAchievements = [TestPlay.DofusAchievementId] });

        Assert.All(path.Steps, step => Assert.True(step.IsDone));
        Assert.Empty(path.QuestsLeft);
        Assert.Empty(path.Requirements);
        Assert.Equal(TimeSpan.Zero, path.Time);
    }

    [Fact]
    public async Task WhatWasDoneForAQuestNotBegunShowsToo()
    {
        await using var play = TestPlay.WithAnOpenSubArea();

        var path = PathOf(play, Character() with { FinishedQuests = [TestPlay.ZoneQuestId] });

        Assert.Equal((TestPlay.ZoneQuestId, true), (path.Steps[0].QuestId, path.Steps[0].IsDone));
        Assert.Equal((TestPlay.NextQuestId, false), (path.Steps[1].QuestId, path.Steps[1].IsDone));
    }

    [Fact]
    public async Task WhatTheQuestsAskOfTheCharacterIsSaidOnce()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var path = PathOf(play, Character() with { Level = 8 });

        // The highest level stands for the others; the first level of a profession, which everyone has, is not said.
        Assert.Equal(
            [
                (DofusRequirementKind.Level, 0, 13, (bool?)false),
                (DofusRequirementKind.Job, 0, 20, false),
                (DofusRequirementKind.Side, 0, 0, null),
                (DofusRequirementKind.Item, TestPlay.LostDofusItemId, 0, false),
            ],
            path.Requirements.Select(asked => (asked.Kind, asked.Id, asked.Level, asked.IsMet)));
        Assert.All(path.Requirements, asked => Assert.Equal(TestPlay.AskingQuestId, asked.QuestId));
        Assert.Null(PathOf(play, null).Requirements[0].IsMet);
        Assert.True(PathOf(play, Character() with { Level = 13 }).Requirements[0].IsMet);
    }

    [Fact]
    public async Task AStepHangsUnderTheFirstThatWaitsForItAndTellsHowManyItOpens()
    {
        await using var play = TestPlay.WithAnOpenSubArea();

        var path = PathOf(play, null);

        Assert.Equal([TestPlay.NextQuestId, 0, 0, 0, 0, 0], path.Steps.Select(step => step.ForId));
        Assert.Equal(TestPlay.ZoneQuestId, path.Before(TestPlay.NextQuestId)!.QuestId);
        Assert.Null(path.Before(TestPlay.ZoneQuestId));
        Assert.Equal((1, 0), (path.CountBehind(TestPlay.ZoneQuestId), path.CountBehind(TestPlay.NextQuestId)));
    }

    [Fact]
    public async Task QuestsThatWaitForEachOtherAreWalkedOnce()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var planner = new QuestPlanner(play.Tables.Quests, play.World.Atlas, null, play.Tables.Dungeons);

        var path = DofusPath.Of(play.Tables, planner, new DofusSource(0, 0, TestPlay.LoopQuestId, 0), null, _now);

        Assert.Equal([(TestPlay.LoopBackQuestId, TestPlay.LoopQuestId), (TestPlay.LoopQuestId, 0)], path.Steps.Select(step => (step.QuestId, step.ForId)));
        Assert.Equal(1, path.CountBehind(TestPlay.LoopQuestId));
    }

    [Fact]
    public async Task AMonstersAchievementHasItsMonstersForSteps()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var planner = new QuestPlanner(play.Tables.Quests, play.World.Atlas, null, play.Tables.Dungeons);
        var achievement = play.Tables.Achievements.Achievements.ToArray()[0];
        var monsters = play.Tables.Achievements.ObjectivesOf(achievement).ToArray().Where(objective => objective.MonsterId > 0).Select(objective => objective.MonsterId);

        var path = DofusPath.Of(play.Tables, planner, new DofusSource(0, achievement.Id, 0, 0), null, _now);

        Assert.NotEmpty(path.Steps);
        Assert.Equal(monsters, path.Steps.Select(step => step.MonsterId));
        Assert.Empty(path.QuestsLeft);
        Assert.True(path.Time > TimeSpan.Zero);
        Assert.Equal(1, DofusPath.Of(play.Tables, planner, new DofusSource(0, achievement.Id, 0, 0), Character() with { FinishedAchievements = [achievement.Id] }, _now).DoneCount / path.Steps.Count);
    }

    [Fact]
    public async Task WhatTwoGoalsShareIsSaidOnceAndTheirItemsAddUp()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var planner = new QuestPlanner(play.Tables.Quests, play.World.Atlas, null, play.Tables.Dungeons);
        DofusSource[] goals = [new(0, 0, TestPlay.NextQuestId, 0), new(0, 0, TestPlay.ZoneQuestId, 0), new(0, 0, TestPlay.OfferingQuestId, 0)];

        var crossings = QuestCrossing.Of(play.Tables, planner, [.. goals.Select(goal => DofusPath.Of(play.Tables, planner, goal, null, _now))], null);

        Assert.Equal([(QuestCrossingKind.Item, TestPlay.Ash, 8), (QuestCrossingKind.Quest, TestPlay.ZoneQuestId, 1)], crossings.Select(crossing => (crossing.Kind, crossing.Id, crossing.Count)));
        Assert.Equal(3, crossings[0].Goals.Length);
        Assert.Equal((0, 1), (crossings[1].Goals[0], crossings[1].Goals[1]));

        // As one way, the quest both take is walked once.
        Assert.Equal([TestPlay.ZoneQuestId, TestPlay.NextQuestId, TestPlay.OfferingQuestId], DofusPath.Of(play.Tables, planner, goals, null, _now).QuestsLeft);
    }

    [Fact]
    public async Task ItsTimeIsARoundFigureUntilEnoughStepsAreMeasured()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var planner = new QuestPlanner(play.Tables.Quests, play.World.Atlas, null, play.Tables.Dungeons);
        var times = new QuestTimes();
        var goal = new DofusSource(0, 0, TestPlay.FreeQuestId, 0);

        var round = DofusPath.Of(play.Tables, planner, goal, null, _now, times);

        Assert.False(round.IsTimeMeasured);
        Assert.Equal((TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(90), TimeSpan.FromMinutes(3)), (round.Span.Least, round.Span.Usual, round.Span.Most));

        times.Remember(Enumerable.Range(1, 5).Select(tens => new QuestTime(QuestStepKind.Talk, 10 * tens, _now)));

        var measured = DofusPath.Of(play.Tables, planner, goal, null, _now, times);

        Assert.True(measured.IsTimeMeasured);
        Assert.Equal((TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(40)), (measured.Span.Least, measured.Span.Usual, measured.Span.Most));
    }

    [Fact]
    public async Task ADofusWithoutASourceHasNoWay()
    {
        await using var play = TestPlay.WithAnOpenSubArea();

        var path = PathOf(play, null, TestPlay.LostDofusItemId);

        Assert.False(path.Source.IsKnown);
        Assert.Empty(path.Steps);
    }

    [Fact]
    public void DofusAreInOrder()
    {
        Assert.Throws<ArgumentException>(() => new DofusCatalog(new DofusSource[] { new(2, 0, 0, 0), new(1, 0, 0, 0) }, new AchievementCatalog(default, default, default)));
    }
}
