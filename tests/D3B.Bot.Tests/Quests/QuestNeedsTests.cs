using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Quests;

public sealed class QuestNeedsTests
{
    [Fact]
    public async Task TheItemsQuestsAskForAddUpAndACraftTakesItsIngredients()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var planner = new QuestPlanner(play.Tables.Quests, play.World.Atlas);

        var needs = QuestNeeds.Of(play.Tables, planner, [TestPlay.ZoneQuestId, TestPlay.OfferingQuestId, TestPlay.CraftQuestId, TestPlay.ZoneQuestId], null);

        Assert.Equal([(TestPlay.Ash, 8), (TestPlay.Chestnut, 2)], needs.Select(need => (need.ItemId, need.Count)));
        Assert.Equal([TestPlay.ZoneQuestId, TestPlay.OfferingQuestId], needs[0].Quests);
    }

    [Fact]
    public async Task WhatAFinishedQuestAskedForIsNoLongerNeeded()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var planner = new QuestPlanner(play.Tables.Quests, play.World.Atlas);
        var state = CharacterState.Chosen(TestPlay.Key, TestPlay.Chosen().Success.Character) with { FinishedQuests = [TestPlay.ZoneQuestId] };

        var need = Assert.Single(QuestNeeds.Of(play.Tables, planner, [TestPlay.ZoneQuestId, TestPlay.OfferingQuestId], state));

        Assert.Equal((TestPlay.Ash, 3), (need.ItemId, need.Count));
    }
}
