using D3B.Engine.Criteria;

namespace D3B.Engine.Tests.Criteria;

public sealed class CriterionTests
{
    private static readonly CriterionFacts _facts = new()
    {
        Level = 50,
        Items = new Dictionary<int, int> { [930] = 3 },
        JobLevels = new Dictionary<int, int> { [28] = 12 },
        Subscribed = true,
        MapId = 191104002,
        SubAreaId = 95,
        AreaId = 0,
        Cell = 302,
    };

    private static CriterionAnswer Answer(string text, CriterionFacts? facts = null)
    {
        return Criterion.Parse(text).Evaluate(facts ?? _facts);
    }

    [Theory]
    [InlineData("PL>49", CriterionAnswer.True)]
    [InlineData("PL<50", CriterionAnswer.False)]
    [InlineData("PL=50", CriterionAnswer.True)]
    [InlineData("PL!50", CriterionAnswer.False)]
    [InlineData("PO=930", CriterionAnswer.True)]
    [InlineData("PO!930", CriterionAnswer.False)]
    [InlineData("PO>930,2", CriterionAnswer.True)]
    [InlineData("PO>930,3", CriterionAnswer.False)]
    [InlineData("PO<931,1", CriterionAnswer.True)]
    [InlineData("PJ=28", CriterionAnswer.True)]
    [InlineData("Pj>28,19", CriterionAnswer.False)]
    [InlineData("PJ!24", CriterionAnswer.True)]
    [InlineData("PZ=1", CriterionAnswer.True)]
    [InlineData("Pm=191104002", CriterionAnswer.True)]
    [InlineData("PB!95", CriterionAnswer.False)]
    [InlineData("Po=0", CriterionAnswer.True)]
    [InlineData("PC=302", CriterionAnswer.True)]
    [InlineData("PC=303", CriterionAnswer.False)]
    [InlineData("CE>0", CriterionAnswer.True)]
    public void AConditionTheBotKnowsIsAnswered(string text, CriterionAnswer expected)
    {
        Assert.Equal(expected, Answer(text));
    }

    [Theory]
    [InlineData("Qf=2450")]
    [InlineData("Sc=3500")]
    [InlineData("PL~50")]
    [InlineData("PL>a")]
    [InlineData("PO>930,2,1")]
    [InlineData("[413]MC=0")]
    [InlineData("Pz=0")]
    public void AConditionTheBotDoesNotKnowIsUnknown(string text)
    {
        Assert.Equal(CriterionAnswer.Unknown, Answer(text));
    }

    [Fact]
    public void AFactNotKnownIsUnknown()
    {
        var nothing = new CriterionFacts();

        Assert.Equal(CriterionAnswer.Unknown, Answer("PL>49", nothing));
        Assert.Equal(CriterionAnswer.Unknown, Answer("PO=930", nothing));
        Assert.Equal(CriterionAnswer.Unknown, Answer("PZ=1", nothing));
        Assert.Equal(CriterionAnswer.Unknown, Answer("Pm=1", nothing));
    }

    [Fact]
    public void ACellNotChosenYetMeetsAConditionSomeCellMeets()
    {
        var planning = _facts with { Cell = null };

        Assert.Equal(CriterionAnswer.True, Answer("#(PC=4|PC=5|PC=18|PC=19)", planning));
        Assert.Equal(CriterionAnswer.True, Answer("PC!4", planning));
        Assert.Equal(CriterionAnswer.False, Answer("PC=560", planning));
    }

    [Theory]
    [InlineData("PL>49&PZ=1", CriterionAnswer.True)]
    [InlineData("PL>49&PL<20", CriterionAnswer.False)]
    [InlineData("PL<20&Qf=1", CriterionAnswer.False)]
    [InlineData("PL>49&Qf=1", CriterionAnswer.Unknown)]
    [InlineData("PL<20|PZ=1", CriterionAnswer.True)]
    [InlineData("Qf=1|PZ=1", CriterionAnswer.True)]
    [InlineData("Qf=1|PL<20", CriterionAnswer.Unknown)]
    [InlineData("PL<20|PL>60", CriterionAnswer.False)]
    public void GroupsAnswerOnThreeValues(string text, CriterionAnswer expected)
    {
        Assert.Equal(expected, Answer(text));
    }

    [Fact]
    public void AndBindsTighterThanOrAndParenthesesGroup()
    {
        Assert.Equal(CriterionAnswer.True, Answer("PL>60&PL<20|PZ=1"));
        Assert.Equal(CriterionAnswer.False, Answer("PL>60&(PL<20|PZ=1)"));
        Assert.Equal(CriterionAnswer.True, Answer("((Qa=1612&Qo>9480)|Qf=1614|PL=50)&PO>930,0"));
    }

    [Theory]
    [InlineData("(PL>49")]
    [InlineData("PL>49)")]
    [InlineData("PL>49&")]
    [InlineData("P")]
    [InlineData("")]
    public void ATextThatCannotBeReadIsUnknown(string text)
    {
        var criterion = Criterion.Parse(text);

        Assert.False(criterion.IsRead);
        Assert.Equal(CriterionAnswer.Unknown, criterion.Evaluate(_facts));
    }

    [Fact]
    public void ACriterionKeepsItsText()
    {
        var criterion = Criterion.Parse("(Qa=610|Qf=610)");

        Assert.True(criterion.IsRead);
        Assert.Equal("(Qa=610|Qf=610)", criterion.Text);
    }

    [Fact]
    public void ACriterionIsAnswerableWhenEachOfItsConditionsAsksWhatABotKnows()
    {
        // Measured on 3.7.14.18's drops (D625): a level bracket a bot answers, a quest or a server's code it cannot.
        Assert.True(Criterion.Parse("PL>9&PL<111").IsAnswerable);
        Assert.True(Criterion.Parse("(Pm=1|Pm=2)&PO!10664").IsAnswerable);
        Assert.False(Criterion.Parse("Qa=385&PO<2269,10").IsAnswerable);
        Assert.False(Criterion.Parse("Ms=0&Mt=1").IsAnswerable);
        Assert.False(Criterion.Parse("PL>(").IsAnswerable);
    }

    [Fact]
    public void AStatesCriterionAsksTheFightersStates()
    {
        var states = new CriterionFacts { States = [7, 135] };

        Assert.Equal(CriterionAnswer.True, Answer("HS=135", states));
        Assert.Equal(CriterionAnswer.False, Answer("HS!7&HS!97&HS!6", states));
        Assert.Equal(CriterionAnswer.True, Answer("HS=3|(HS=7&HS!6)", states));
        Assert.Equal(CriterionAnswer.True, Answer("HS!7", new CriterionFacts { States = [] }));
        Assert.Equal(CriterionAnswer.Unknown, Answer("HS!7", new CriterionFacts()));
    }

    [Fact]
    public void AQuestsStartAsksTheQuestsTheObjectivesTheClassAndTheAchievements()
    {
        // The criterion of a quest its NPC refused, then offered once the objective was met (D648).
        const string during = "(Qa=1959&Qo>13855)|Qf=1959";

        var facts = new CriterionFacts { FinishedQuests = new HashSet<int> { 2009 }, ActiveQuests = new HashSet<int> { 1959 }, FinishedAchievements = new HashSet<int> { 586 }, Breed = 21, ObjectiveProgress = _ => 0 };

        Assert.Equal(CriterionAnswer.False, Answer(during, facts));
        Assert.Equal(CriterionAnswer.True, Answer(during, facts with { ObjectiveProgress = _ => 1 }));
        Assert.Equal(CriterionAnswer.Unknown, Answer(during, facts with { ObjectiveProgress = _ => null }));
        Assert.Equal(CriterionAnswer.True, Answer("Qf=2009&PG=21&OA=586&QF>2009,0", facts));
        Assert.Equal(CriterionAnswer.False, Answer("Qf=2009&PG=1", facts));

        // What a monster drops for an objective, while it is under way (D649).
        Assert.Equal(CriterionAnswer.True, Answer("Qa=1959&Qo<13781", facts));
        Assert.Equal(CriterionAnswer.True, Answer("Qo=13781", facts));
        Assert.Equal(CriterionAnswer.False, Answer("Qa=1959&Qo<13781", facts with { ObjectiveProgress = _ => 1 }));
        Assert.Equal(CriterionAnswer.Unknown, Answer("PG=1", new CriterionFacts()));
    }

    [Fact]
    public void WhatKeepsACriterionFromBeingMetIsWhatFailsOfTheNearestAlternative()
    {
        var facts = new CriterionFacts { Level = 20, FinishedQuests = new HashSet<int>(), Breed = 21 };

        Assert.Equal([new CriterionCondition("Qf", '=', 7), new CriterionCondition("PL", '>', 29)], Criterion.Parse("Qf=7&PL>29&PL>9").Unmet(facts));
        Assert.Equal([new CriterionCondition("Qf", '=', 8)], Criterion.Parse("(Qf=7&PG=2)|(Qf=8&PG=21)").Unmet(facts));
        Assert.Empty(Criterion.Parse("PL>9").Unmet(facts));
    }
}
