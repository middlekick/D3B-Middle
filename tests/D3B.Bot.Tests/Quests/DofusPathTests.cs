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
