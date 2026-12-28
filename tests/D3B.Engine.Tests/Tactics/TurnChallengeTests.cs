using System.Collections.Immutable;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;

namespace D3B.Engine.Tests.Tactics;

public sealed class TurnChallengeTests
{
    private const int Spell = 200;

    public static TheoryData<string> Kept =>
    [
        "TM=1,0", "Tm<1,0", "TM=m,0&TT=0,0", "SAt0", "TD<2,hc0,hc0", "TD>1,hc0,hc0", "TD>1,hc0,e1", "TD<2,hc0,whb", "SP=te,l,hc0,hc0",
        "SP=te,d,hc0,hc0", "SV=te,hc0,e1,s1,a", "SV=te,hc0,e1,s0,v", "TD<2,hc0,e1", "SC=hc0,e,s",
        "SO!e0,hc0,h", "CK~1", "Ck~1", "CK~!,1", "CC=e0,m1,k,k", "CO=e0,m1,tk,n", "SL<1", "SL>1", "SF=1",
    ];

    private static (ImaginedFight Fight, FightKnowledge Knowledge) Standing(int movementPoints, params Combatant[] others)
    {
        var actor = Caster() with { MovementPoints = movementPoints };
        var fight = new ImaginedFight { Map = Open(), Fighters = [actor, .. others], ActorId = actor.Id, Round = 2 };
        var knowledge = new FightKnowledge { TurnPoints = ImmutableDictionary<long, (int, int)>.Empty.Add(actor.Id, (6, 3)) };

        return (fight, knowledge);
    }

    private static Combatant Ally(int cell)
    {
        return new Combatant { Id = 2, Team = 0, Cell = cell, Life = 100, MaxLife = 100 };
    }

    private static bool Ends(TurnEnd end, ImaginedFight fight)
    {
        return new TurnChallenge { End = end }.IsKept(fight, FightKnowledge.Empty);
    }

    [Theory]
    [MemberData(nameof(Kept))]
    public void TheOwnersCriteriaAreKept(string completion)
    {
        Assert.NotNull(TurnChallenge.Of(completion, 100));
    }

    [Theory]
    [InlineData("SW<3,0")]
    [InlineData("Sa=0,hc0")]
    [InlineData("ST<20")]
    [InlineData("CK#,1")]
    [InlineData("Ta=0,77,1&Tb=0,1")]
    [InlineData("Ma=1")]
    [InlineData("")]
    [InlineData(null)]
    public void AnyOtherCriterionIsNot(string? completion)
    {
        Assert.Null(TurnChallenge.Of(completion, 100));
    }

    [Fact]
    public void TheMostLossIsThreeQuartersOfWhatKeepsTheRewardAMinuteTheSame()
    {
        Assert.Equal(0.375, TurnChallenge.Of("SAt0", 100)!.MostLoss, 6);
        Assert.Equal(0.75 * 0.45 / 1.45, TurnChallenge.Of("SAt0", 45)!.MostLoss, 6);
        Assert.Equal(0, TurnChallenge.Of("SAt0", 0)!.MostLoss);
    }

    [Fact]
    public void StatueIsKeptOnlyWhileNoMovementPointIsUsed()
    {
        var still = new TurnChallenge { Movement = TurnMovement.Still };

        Assert.True(still.IsKept(Standing(3).Fight, Standing(3).Knowledge));
        Assert.False(still.IsKept(Standing(2).Fight, Standing(2).Knowledge));
        Assert.False(still.AllowsWalk(Standing(3).Fight, Standing(3).Knowledge, 2));
    }

    [Fact]
    public void StatueIsBrokenByAMoveThatUsesNoMovementPoint()
    {
        // A jump or a teleport of its own: the fighter leaves its cell with its points whole.
        var still = new TurnChallenge { Movement = TurnMovement.Still, StartCell = Off(2, 0) };

        Assert.False(still.IsKept(Standing(3).Fight, Standing(3).Knowledge));
        Assert.True((still with { StartCell = Middle }).IsKept(Standing(3).Fight, Standing(3).Knowledge));
    }

    [Fact]
    public void ThePriceRisesAsTheFightNearsItsEndButNeverToAWholeTurn()
    {
        var versatile = TurnChallenge.Of("SAt0", 100)!;

        Assert.Equal(0.375, versatile.Nearing(1).MostLoss, 6);
        Assert.Equal(0.75, versatile.Nearing(0.5).MostLoss, 6);
        Assert.Equal(0.9, versatile.Nearing(0).MostLoss, 6);
        Assert.Equal(0, TurnChallenge.Of("SAt0", 0)!.Nearing(0).MostLoss);
        Assert.Equal(double.PositiveInfinity, versatile.KeptThisTurn().Nearing(0.5).MostLoss);
        Assert.Equal(0.75, TurnChallenge.Together([TurnChallenge.Of("SAt0", 50)!.Nearing(0.5), TurnChallenge.Of("TM=1,0", 50)!.Nearing(0.5)]).MostLoss, 6);
    }

    [Fact]
    public void AFightWonAsksForItsMovementPointsStillButNotForWhereItEnds()
    {
        // Measured on the owner's fights (D639): 11 of 11 En ligne de mire won so, and 4 of 4 Nomade lost with points left.
        var dead = Enemy(-1, Off(6, 0)) with { IsAlive = false, Life = 0 };
        var (fight, knowledge) = Standing(2, dead);

        Assert.True(new TurnChallenge { End = TurnEnd.InSightOfAnEnemy }.IsKept(fight, knowledge));
        Assert.True(new TurnChallenge { TurnKills = TurnKills.EndsOnOne, KilledOn = [dead.Cell] }.IsKept(fight, knowledge));
        Assert.False(new TurnChallenge { Movement = TurnMovement.AllPoints }.IsKept(fight, knowledge));
        Assert.False(new TurnChallenge { End = TurnEnd.InSightOfAnEnemy }.IsKept(Standing(2, dead, dead with { Id = -2, Cell = Combatant.NoCell, IsAlive = true, Life = 9 }).Fight, knowledge));
    }

    [Fact]
    public void AChallengeTheTurnKeptIsKeptWhateverItCosts()
    {
        var kept = TurnChallenge.Of("Tm<1,0", 45)!.KeptThisTurn();

        Assert.Equal(double.PositiveInfinity, kept.MostLoss);
        Assert.Equal(TurnMovement.Still, kept.Movement);
    }

    [Fact]
    public void ZombieIsKeptOnExactlyOneMovementPoint()
    {
        var zombie = new TurnChallenge { Movement = TurnMovement.OnePoint };
        var (fight, knowledge) = Standing(3);

        Assert.False(zombie.IsKept(fight, knowledge));
        Assert.True(zombie.IsKept(Standing(2).Fight, knowledge));
        Assert.False(zombie.IsKept(Standing(1).Fight, knowledge));
        Assert.True(zombie.AllowsWalk(fight, knowledge, 2));
        Assert.False(zombie.AllowsWalk(fight, knowledge, 1));
    }

    [Fact]
    public void NomadeIsKeptOnceEveryMovementPointIsUsed()
    {
        var nomade = new TurnChallenge { Movement = TurnMovement.AllPoints };

        Assert.False(nomade.IsKept(Standing(1).Fight, Standing(1).Knowledge));
        Assert.True(nomade.IsKept(Standing(0).Fight, Standing(0).Knowledge));
        Assert.True(nomade.AllowsWalk(Standing(3).Fight, Standing(3).Knowledge, 1));
    }

    [Fact]
    public void VersatileCastsEachSpellOnceATurn()
    {
        var versatile = new TurnChallenge { EachActionOnce = true };
        var (fight, knowledge) = Standing(3);
        var cast = fight with { History = fight.History.Cast(Spell, null, fight.Round) };
        var twice = cast with { History = cast.History.Cast(Spell, null, fight.Round) };
        var lastTurn = fight with { History = fight.History.Cast(Spell, null, fight.Round - 1) };

        Assert.True(versatile.AllowsCast(fight, Spell));
        Assert.False(versatile.AllowsCast(cast, Spell));
        Assert.True(versatile.AllowsCast(cast, Spell + 1));
        Assert.True(versatile.AllowsCast(lastTurn, Spell));
        Assert.True(versatile.IsKept(cast, knowledge));
        Assert.False(versatile.IsKept(twice, knowledge));
    }

    [Fact]
    public void TheEndsBesideAFighterAreThoseOneCellAway()
    {
        var beside = Standing(3, Ally(Off(1, 0)), Enemy(-1, Off(5, 0))).Fight;
        var apart = Standing(3, Ally(Off(1, 1)), Enemy(-1, Off(0, -1))).Fight;

        Assert.True(Ends(TurnEnd.BesideAnAlly, beside));
        Assert.False(Ends(TurnEnd.AwayFromAllies, beside));
        Assert.True(Ends(TurnEnd.AwayFromEnemies, beside));
        Assert.False(Ends(TurnEnd.BesideAnAlly, apart));
        Assert.True(Ends(TurnEnd.AwayFromAllies, apart));
        Assert.False(Ends(TurnEnd.AwayFromEnemies, apart));
        Assert.False(Ends(TurnEnd.BesideAnEnemy, beside));
        Assert.True(Ends(TurnEnd.BesideAnEnemy, apart));
    }

    [Fact]
    public void AnEndBesideAnObstacleIsBesideACellNotWalkedOn()
    {
        var open = Standing(3).Fight;

        Assert.False(Ends(TurnEnd.BesideAnObstacle, open));
        Assert.True(Ends(TurnEnd.BesideAnObstacle, open with { Map = Open(Off(0, 1)) }));
        Assert.False(Ends(TurnEnd.BesideAnObstacle, open with { Map = Open(Off(1, 1)) }));
    }

    [Fact]
    public void AnEndInLineOrInDiagonalIsOnAnAllysRowColumnOrDiagonal()
    {
        Assert.True(Ends(TurnEnd.InLineWithAnAlly, Standing(3, Ally(Off(4, 0))).Fight));
        Assert.True(Ends(TurnEnd.InLineWithAnAlly, Standing(3, Ally(Off(0, -3))).Fight));
        Assert.False(Ends(TurnEnd.InLineWithAnAlly, Standing(3, Ally(Off(2, 1))).Fight));
        Assert.True(Ends(TurnEnd.InDiagonalWithAnAlly, Standing(3, Ally(Off(2, -2))).Fight));
        Assert.False(Ends(TurnEnd.InDiagonalWithAnAlly, Standing(3, Ally(Off(2, 1))).Fight));
        Assert.False(Ends(TurnEnd.InDiagonalWithAnAlly, Standing(3).Fight));
    }

    [Fact]
    public void AnEndInSightIsOneAVisibleEnemySees()
    {
        var seen = Standing(3, Enemy(-1, Off(4, 0))).Fight;
        var hidden = seen with { Map = WithPillars(Off(2, 0)) };
        var invisible = Standing(3, Enemy(-1, Off(4, 0)) with { IsVisible = false }).Fight;

        Assert.True(Ends(TurnEnd.InSightOfAnEnemy, seen));
        Assert.False(Ends(TurnEnd.OutOfEnemiesSight, seen));
        Assert.False(Ends(TurnEnd.InSightOfAnEnemy, hidden));
        Assert.True(Ends(TurnEnd.OutOfEnemiesSight, hidden));
        Assert.True(Ends(TurnEnd.OutOfEnemiesSight, invisible));
    }

    [Fact]
    public void ADeadFighterKeepsWhatItCannotPlay()
    {
        var (fight, knowledge) = Standing(3);
        var dead = fight.With(fight.Actor with { IsAlive = false });

        Assert.True(new TurnChallenge { Movement = TurnMovement.OnePoint, End = TurnEnd.BesideAnAlly }.IsKept(dead, knowledge));
    }

    [Theory]
    [InlineData("TM=1,0", ChallengeDifficulty.Easy)]
    [InlineData("CK#799,1", ChallengeDifficulty.Easy)]
    [InlineData("SO=hc0,e1,d", ChallengeDifficulty.Medium)]
    [InlineData("TD<1,hc0,k1", ChallengeDifficulty.Medium)]
    [InlineData(TurnChallenge.ByTheWeapon, ChallengeDifficulty.Hard)]
    [InlineData("SW<1,1", ChallengeDifficulty.Hard)]
    public void EachCriterionHasItsDifficulty(string completion, ChallengeDifficulty difficulty)
    {
        Assert.Equal(difficulty, TurnChallenge.Of(completion, 100)?.Difficulty);
    }

    [Fact]
    public void ABosssAchievementNamesItsMonsterAndTheEffectsNeverCast()
    {
        Assert.Equal((ChallengeKills.TargetFirst, 799), (TurnChallenge.Of("CK#799,1", 0)!.Kills, TurnChallenge.Of("CK#799,1", 0)!.TargetMonsterId));
        Assert.Equal((ChallengeKills.TargetLast, 799), (TurnChallenge.Of("Ck#799,1", 0)!.Kills, TurnChallenge.Of("Ck#799,1", 0)!.TargetMonsterId));
        Assert.Equal([77, 127], TurnChallenge.Of("Ta=0,77,1&Ta=0,127,1", 0)!.ForbiddenEffects);
    }

    [Fact]
    public void EconomeCastsNoSpellTwiceInTheFight()
    {
        var (fight, _) = Standing(3);
        var saver = TurnChallenge.Of("SAg0", 100)!;
        var cast = fight with { History = fight.History.Cast(Spell, null, fight.Round - 1) };

        Assert.True(saver.AllowsCast(fight, Spell));
        Assert.False(saver.AllowsCast(cast, Spell));
        Assert.True(saver.AllowsCast(cast, Spell + 1));
        Assert.Null(saver.Cast(cast, cast, [], Spell, Off(0, 0)));
    }

    [Fact]
    public void BlitzkriegLeavesNoEnemyHurt()
    {
        var hurt = Enemy(-1, Off(4, 0)) with { Life = 50, MaxLife = 100 };
        var (whole, knowledge) = Standing(3, hurt with { Life = 100 });
        var blitz = TurnChallenge.Of("SW<1,1", 100)!;

        Assert.True(blitz.IsKept(whole, knowledge));
        Assert.False(blitz.IsKept(whole.With(hurt), knowledge));
        Assert.True(blitz.IsKept(whole.With(hurt with { Life = 0, IsAlive = false }), knowledge));
    }

    [Fact]
    public void ATurnThatKilledOwesWhatItsChallengeAsks()
    {
        var (fight, knowledge) = Standing(3, Enemy(-1, Off(4, 0)));
        var two = TurnChallenge.Of("TK~2,e0,e1,te", 100)!;
        var all = TurnChallenge.Of("TK~a,e0,e1,gt", 100)!;
        var conqueror = TurnChallenge.Of("TD<1,hc0,k1", 100)!;
        var none = fight.With(fight.Find(-1)! with { Life = 0, IsAlive = false });

        // No kill, nothing owed.
        Assert.True(two.IsKept(fight, knowledge) && all.IsKept(fight, knowledge) && conqueror.IsKept(fight, knowledge));

        Assert.False((two with { KilledOn = [10] }).IsKept(fight, knowledge));
        Assert.True((two with { KilledOn = [10, 11] }).IsKept(fight, knowledge));
        Assert.False((all with { KilledOn = [10] }).IsKept(fight, knowledge));
        Assert.True((all with { KilledOn = [10] }).IsKept(none, knowledge));
        Assert.False((conqueror with { KilledOn = [10] }).IsKept(fight, knowledge));
        Assert.True((conqueror with { KilledOn = [10, Middle] }).IsKept(fight, knowledge));
    }

    [Fact]
    public void SeveralChallengesAreKeptTogetherAtThePriceOfTheirBonuses()
    {
        var zombie = TurnChallenge.Of("TM=1,0", 60)!;
        var versatile = TurnChallenge.Of("SAt0", 40)!;
        var together = TurnChallenge.Together([zombie, versatile]);
        var (fight, knowledge) = Standing(2);
        var cast = fight with { History = fight.History.Cast(Spell, null, fight.Round) };

        // As one challenge of 100 %.
        Assert.Equal(0.375, together.MostLoss, 6);
        Assert.False(together.AllowsCast(cast, Spell));
        Assert.True(together.IsKept(fight, knowledge));
        Assert.False(together.IsKept(fight.With(fight.Actor with { MovementPoints = 3 }), knowledge));
        Assert.Equal(double.PositiveInfinity, TurnChallenge.Together([zombie, versatile.KeptThisTurn()]).MostLoss);
    }
}
