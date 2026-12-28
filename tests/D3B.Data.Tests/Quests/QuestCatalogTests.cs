using D3B.Data.Quests;

namespace D3B.Data.Tests.Quests;

public sealed class QuestCatalogTests
{
    [Fact]
    public void AQuestGivesWhatItAsksForAndWhereItStarts()
    {
        var quests = TestTables.Quests();

        Assert.True(quests.TryGetQuest(10, out var quest));
        Assert.Equal([100, 101], quests.ObjectivesOf(quest).ToArray().Select(objective => objective.Id));
        Assert.Equal([new QuestStart(70, 5)], quests.StartsOf(quest).ToArray());
        Assert.Equal("PL>9", quests.CriterionOf(10));
        Assert.Equal("", quests.CriterionOf(11));
        Assert.False(quests.TryGetQuest(11, out _));
    }

    [Fact]
    public void AnNpcAnObjectiveDoesNotPlaceIsFoundByTheOthers()
    {
        var quests = TestTables.Quests();

        Assert.Equal([71], quests.MapsOfNpc(6));
        Assert.Equal([70], quests.MapsOfNpc(5));
        Assert.Empty(quests.MapsOfNpc(31));
    }

    [Fact]
    public void AQuestWithoutItsCriterionIsRefused()
    {
        var quests = TestTables.Quests();

        Assert.Throws<ArgumentException>(() => new QuestCatalog(quests.Quests, quests.Objectives, quests.Starts, ReadOnlyMemory<string>.Empty, quests.Categories));
    }
}
