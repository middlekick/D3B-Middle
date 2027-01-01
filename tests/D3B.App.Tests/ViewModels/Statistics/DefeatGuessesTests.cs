using D3B.App.ViewModels.Statistics;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Protocol.Game;

namespace D3B.App.Tests.ViewModels.Statistics;

/// <summary>What may explain a defeat, drawn from its figures alone (D804).</summary>
public sealed class DefeatGuessesTests
{
    private const long Self = 42;

    private static FightReport Fight(FightOutcome outcome = FightOutcome.Lost, int rounds = 5, int life = 1_000)
    {
        return new FightReport(Guid.NewGuid(), new CharacterKey(7, Self), 1, DateTimeOffset.UnixEpoch, outcome)
        {
            Rounds = rounds,
            LifeAtStart = life,
            MaxLifeAtStart = 1_000,
            Allies = [new FightReportAlly(Self, null, 1_000) { DiedOn = rounds }],
            Foes = [new FightReportFoe(1, true, 500, 1_000), new FightReportFoe(2, false, 0, 1_000)],
            Losses = [new FightReportLoss(1, 1, Self, 250), new FightReportLoss(2, 2, Self, 250), new FightReportLoss(3, 1, Self, 250), new FightReportLoss(4, 2, Self, 250)],
        };
    }

    [Fact]
    public void ADefeatWhoseFiguresSayNothingHasNoSupposition()
    {
        Assert.Empty(DefeatGuesses.Of(Fight(), []));
    }

    [Fact]
    public void AFightWonIsNeverExplained()
    {
        Assert.Empty(DefeatGuesses.Of(Fight(FightOutcome.Won, life: 100), []));
    }

    [Fact]
    public void EachSuppositionFollowsItsOwnFigure()
    {
        Assert.Equal([DefeatGuess.BeganHurt], DefeatGuesses.Of(Fight(life: 790), []));

        // A teammate's losses are not the character's.
        Assert.Equal([DefeatGuess.Burst], DefeatGuesses.Of(Fight() with { Losses = [new(1, 1, Self, 250), new(2, 1, Self, 200), new(2, 2, Self, 350), new(3, 1, 43, 9_000)] }, []));
        Assert.Equal([DefeatGuess.OneStriker], DefeatGuesses.Of(Fight() with { Losses = [new(1, 1, Self, 300), new(2, 1, Self, 300), new(3, 2, Self, 300)] }, []));
        Assert.Equal([DefeatGuess.TooStrong], DefeatGuesses.Of(Fight() with { Foes = [new(1, true, 900, 1_000), new(2, true, 900, 1_000)] }, []));
        Assert.Equal([DefeatGuess.Close], DefeatGuesses.Of(Fight() with { Foes = [new(1, true, 90, 1_000), new(2, false, 0, 1_000)] }, []));
    }

    [Fact]
    public void ALongFightIsToldLongOnlyOnceTheUsualOnesAreKnown()
    {
        var won = new[] { Fight(FightOutcome.Won, 4), Fight(FightOutcome.Won, 4), Fight(FightOutcome.Won, 4) };

        Assert.Empty(DefeatGuesses.Of(Fight(rounds: 7), won[..2]));
        Assert.Empty(DefeatGuesses.Of(Fight(rounds: 6), won));
        Assert.Equal([DefeatGuess.Long], DefeatGuesses.Of(Fight(rounds: 7), won));
    }

    [Fact]
    public void TheWorstRoundAddsEveryBlowOfIt()
    {
        Assert.Equal((2, 550), DefeatGuesses.WorstRound(Fight() with { Losses = [new(1, 1, Self, 400), new(2, 1, Self, 250), new(2, 2, Self, 300)] }));
        Assert.Null(DefeatGuesses.WorstRound(Fight() with { Losses = [] }));
    }
}
