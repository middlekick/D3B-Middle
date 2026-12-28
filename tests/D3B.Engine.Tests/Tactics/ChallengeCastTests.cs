using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>A challenge of the blows and the kills is kept or broken cast by cast (D497).</summary>
public sealed class ChallengeCastTests
{
    private const int Spell = 200;
    private const long Target = -1;
    private const long Other = -2;
    private const long Third = -3;

    private static readonly EffectElement[] _earth = [EffectElement.Earth];

    private static ImaginedFight Fight(params Combatant[] others)
    {
        var actor = Caster();

        return new ImaginedFight { Map = Open(), Fighters = [actor, .. others], ActorId = actor.Id, Round = 2 };
    }

    private static ImaginedFight Fight()
    {
        return Fight(Enemy(Target, Off(2, 0)) with { Level = 10 }, Enemy(Other, Off(0, 2)) with { Level = 20 }, Enemy(Third, Off(-2, 0)) with { Level = 30 });
    }

    private static Combatant Friend(long id, int cell)
    {
        return new Combatant { Id = id, Team = 0, Cell = cell, Life = 100, MaxLife = 100 };
    }

    private static ImaginedFight Struck(ImaginedFight fight, long id, int loss = 10)
    {
        var fighter = fight.Find(id)!;

        return fight.With(fighter with { Life = Math.Max(0, fighter.Life - loss), IsAlive = fighter.Life > loss });
    }

    private static ImaginedFight Killed(ImaginedFight fight, long id)
    {
        return Struck(fight, id, fight.Find(id)!.Life);
    }

    private static bool Keeps(TurnChallenge challenge, ImaginedFight before, ImaginedFight after, int? cell = null)
    {
        return challenge.Cast(before, after, _earth, Spell, cell ?? Off(0, 0)) is not null;
    }

    [Fact]
    public void PremierKillsNoEnemyBeforeItsTarget()
    {
        var premier = TurnChallenge.Of("CK~1", 100)! with { TargetId = Target };
        var fight = Fight();

        Assert.False(Keeps(premier, fight, Killed(fight, Other)));
        Assert.True(Keeps(premier, fight, Struck(fight, Other)));
        Assert.True(Keeps(premier, fight, Killed(fight, Target)));
        Assert.True(Keeps(premier, Killed(fight, Target), Killed(Killed(fight, Target), Other)));

        // One cast killing the target and another enemy at once: the nearest to its cell dies first (D641).
        Assert.True(Keeps(premier, fight, Killed(Killed(fight, Target), Other), Off(2, 0)));
        Assert.False(Keeps(premier, fight, Killed(Killed(fight, Target), Other), Off(0, 2)));
    }

    [Fact]
    public void DernierKillsItsTargetOnlyOnceTheOthersAreDead()
    {
        var dernier = TurnChallenge.Of("Ck~1", 100)! with { TargetId = Target };
        var fight = Fight();
        var last = Killed(Killed(fight, Other), Third);

        Assert.False(Keeps(dernier, fight, Killed(fight, Target)));
        Assert.True(Keeps(dernier, fight, Killed(fight, Other)));
        Assert.True(Keeps(dernier, last, Killed(last, Target)));
        Assert.True(Keeps(dernier, Killed(fight, Other), Killed(Killed(Killed(fight, Other), Third), Target), Off(-2, 0)));
        Assert.False(Keeps(dernier, Killed(fight, Other), Killed(Killed(Killed(fight, Other), Third), Target), Off(2, 0)));
    }

    [Theory]
    [InlineData(0, 1, 1, 0)]
    [InlineData(1, 0, 0, -1)]
    [InlineData(0, -1, -1, 0)]
    [InlineData(-1, -1, -1, 1)]
    [InlineData(2, 1, -1, 2)]
    public void EnemiesAsNearTheCellDieClockwise(int firstX, int firstY, int nextX, int nextY)
    {
        var premier = TurnChallenge.Of("CK~1", 100)!;
        var fight = Fight(Enemy(Target, Off(firstX, firstY)), Enemy(Other, Off(nextX, nextY)), Enemy(Third, Off(4, 0)));
        var dead = Killed(Killed(fight, Target), Other);

        Assert.True(Keeps(premier with { TargetId = Target }, fight, dead));
        Assert.False(Keeps(premier with { TargetId = Other }, fight, dead));
    }

    [Fact]
    public void AnEnemyLeftWithinTheBlowsRollCountsAsOneThatMayDie()
    {
        // Measured (D641): left with under a tenth of what the cast took from it, 16 of 72 died.
        var hitman = TurnChallenge.Of("CC=e0,m1,k,k", 100)! with { TargetId = Target };
        var fight = Fight();
        var life = fight.Find(Other)!.Life;

        Assert.False(Keeps(hitman, fight, Struck(fight, Other, life - 4)));
        Assert.True(Keeps(hitman, fight, Struck(fight, Other, life - 15)));
        Assert.True(Keeps(hitman, fight, Struck(fight, Target, life - 4)));
    }

    [Fact]
    public void CruelKillsTheEnemiesFromTheLowestLevel()
    {
        var cruel = TurnChallenge.Of("SL<1", 100)!;
        var fight = Fight();
        var tie = fight.With(fight.Find(Other)! with { Level = 10 });

        Assert.True(Keeps(cruel, fight, Killed(fight, Target)));
        Assert.False(Keeps(cruel, fight, Killed(fight, Other)));
        Assert.True(Keeps(cruel, Killed(fight, Target), Killed(Killed(fight, Target), Other)));
        Assert.True(Keeps(cruel, fight, Killed(Killed(fight, Target), Other), Off(2, 0)));
        Assert.False(Keeps(cruel, fight, Killed(Killed(fight, Target), Other), Off(0, 2)));
        Assert.False(Keeps(cruel, fight, Killed(Killed(fight, Target), Third)));
        Assert.True(Keeps(cruel, tie, Killed(tie, Other)));
    }

    [Fact]
    public void OrdonneKillsTheEnemiesFromTheHighestLevel()
    {
        var ordered = TurnChallenge.Of("SL>1", 100)!;
        var fight = Fight();

        Assert.True(Keeps(ordered, fight, Killed(fight, Third)));
        Assert.False(Keeps(ordered, fight, Killed(fight, Target)));
        Assert.True(Keeps(ordered, Killed(fight, Third), Killed(Killed(fight, Third), Other)));
    }

    [Fact]
    public void ElitisteStrikesNoEnemyButItsTargetWhileItLives()
    {
        var elitist = TurnChallenge.Of("CK~!,1", 100)! with { TargetId = Target };
        var fight = Fight();
        var dead = Killed(fight, Target);

        Assert.False(Keeps(elitist, fight, Struck(fight, Other)));
        Assert.False(Keeps(elitist, fight, Struck(Struck(fight, Target), Other)));
        Assert.True(Keeps(elitist, fight, Struck(fight, Target)));
        Assert.True(Keeps(elitist, dead, Struck(dead, Other)));
    }

    [Fact]
    public void TueurAVueStrikesItsTargetThenTheNearestEnemyOnceItIsDead()
    {
        var sight = TurnChallenge.Of("CO=e0,m1,tk,n", 100)! with { TargetId = Target };
        var fight = Fight(Enemy(Target, Off(1, 0)), Enemy(Other, Off(0, 4)), Enemy(Third, Off(-2, 0)));
        var next = sight.Cast(fight, Killed(fight, Target), _earth, Spell, Off(0, 0));

        Assert.False(Keeps(sight, fight, Struck(fight, Third)));
        Assert.Equal(Third, next?.TargetId);
        Assert.Null(next!.Cast(Killed(fight, Target), Struck(Killed(fight, Target), Other), _earth, Spell, Off(0, 0)));
    }

    [Fact]
    public void TueurAGagesKillsOnlyItsTargetAndNoneOnceItIsDeadUntilTheServerNamesTheNext()
    {
        var hitman = TurnChallenge.Of("CC=e0,m1,k,k", 100)! with { TargetId = Target };
        var fight = Fight();
        var dead = Killed(fight, Target);

        Assert.True(Keeps(hitman, fight, Killed(fight, Target)));
        Assert.False(Keeps(hitman, fight, Killed(fight, Other)));
        Assert.True(Keeps(hitman, fight, Struck(fight, Other)));
        Assert.False(Keeps(hitman, dead, Killed(dead, Other)));
        Assert.True(Keeps(hitman with { TargetId = Other }, dead, Killed(dead, Other)));
    }

    [Fact]
    public void FocusStrikesNoOtherEnemyUntilTheOneStruckIsDead()
    {
        var focus = TurnChallenge.Of("SF=1", 100)!;
        var fight = Fight();
        var struck = focus.Cast(fight, Struck(fight, Target), _earth, Spell, Off(0, 0));
        var dead = Killed(fight, Target);

        Assert.Equal(Target, struck?.FocusId);
        Assert.Null(struck!.Cast(fight, Struck(fight, Other), _earth, Spell, Off(0, 0)));
        Assert.Null(focus.Cast(fight, Struck(Struck(fight, Target), Other), _earth, Spell, Off(0, 0)));
        Assert.Null(struck.Cast(fight, dead, _earth, Spell, Off(0, 0))?.FocusId);
        Assert.Equal(Other, (focus with { FocusId = Target }).Cast(dead, Struck(dead, Other), _earth, Spell, Off(0, 0))?.FocusId);
    }

    [Fact]
    public void CruelAndOrdonneLeaveTheEnemiesSummonsOut()
    {
        var cruel = TurnChallenge.Of("SL<1", 100)!;
        var fight = Fight();
        var summoned = fight with { Fighters = [.. fight.Fighters, Enemy(-4, Off(3, 3)) with { Level = 1, SummonerId = Third }] };

        Assert.True(Keeps(cruel, summoned, Killed(summoned, Target)));
        Assert.True(Keeps(cruel, summoned, Killed(summoned, -4)));
    }

    [Fact]
    public void ElementaireStrikesInTheElementTheFightersFirstBlowBoundItTo()
    {
        var elemental = TurnChallenge.Of("SC=hc0,e,s", 100)!;
        var fight = Fight();
        var struck = Struck(fight, Target);
        EffectElement[] fire = [EffectElement.Fire];
        EffectElement[] both = [EffectElement.Earth, EffectElement.Fire];

        Assert.Equal(EffectElement.Earth, elemental.Cast(fight, struck, _earth, Spell, Off(0, 0))?.Element);
        Assert.Null(elemental.Cast(fight, struck, both, Spell, Off(0, 0)));
        Assert.Null((elemental with { Element = EffectElement.Earth }).Cast(fight, struck, fire, Spell, Off(0, 0)));
        Assert.NotNull((elemental with { Element = EffectElement.Earth }).Cast(fight, fight, fire, Spell, Off(0, 0)));
        Assert.NotNull((elemental with { Element = EffectElement.Neutral }).Cast(fight, struck, [EffectElement.Neutral], Spell, Off(0, 0)));
    }

    [Fact]
    public void SansCoeurHealsNoAllyButTheFighterItself()
    {
        var heartless = TurnChallenge.Of("SO!e0,hc0,h", 100)!;
        var fight = Fight(new Combatant { Id = 2, Team = 0, Cell = Off(1, 0), Life = 50, MaxLife = 100 });
        var healed = fight.With(fight.Find(2)! with { Life = 70 });
        var self = fight.With(fight.Actor with { Life = 60 }) with { };
        var wounded = fight.With(fight.Actor with { Life = 50 });

        Assert.Null(heartless.Cast(fight, healed, _earth, Spell, Off(0, 0)));
        Assert.NotNull(heartless.Cast(wounded, self, _earth, Spell, Off(0, 0)));
    }

    [Fact]
    public void ImprevisibleStrikesTheTargetAloneAndNoneOnceItIsDead()
    {
        var fight = Fight();
        var target = TurnChallenge.Of("CC=e0,m1,gk,d", 100)!;
        var named = target with { TargetId = Target };
        var dead = Killed(fight, Target);

        Assert.True(Keeps(target, fight, Struck(fight, Other)));
        Assert.True(Keeps(named, fight, Struck(fight, Target)));
        Assert.False(Keeps(named, fight, Struck(fight, Other)));
        Assert.False(Keeps(named, dead, Struck(dead, Other)));
    }

    [Fact]
    public void DuelLeavesAnAllysEnemyToIt()
    {
        var fight = Fight();
        var duel = TurnChallenge.Of("SO=hc0,e1,d", 100)! with { TakenIds = [Target] };

        Assert.False(Keeps(duel, fight, Struck(fight, Target)));
        Assert.True(Keeps(duel, fight, Struck(fight, Other)));
    }

    [Fact]
    public void PartageLeavesAnEnemyForEachAllyWithoutAKill()
    {
        var share = TurnChallenge.Of("Sk>0,1", 100)!;
        var fight = Fight(Friend(2, Off(0, -3)), Enemy(Target, Off(2, 0)), Enemy(Other, Off(0, 2)));
        var one = Killed(fight, Other);

        Assert.True(Keeps(share, fight, one));
        Assert.False(Keeps(share, one, Killed(one, Target)));
        Assert.True(Keeps(share with { KillerIds = [2] }, one, Killed(one, Target)));
    }

    [Fact]
    public void AKillHangsOnItsPlace()
    {
        var pin = TurnChallenge.Of("SK<2,hc0,e1,a,whb", 100)!;
        var mirror = TurnChallenge.Of("SK=,e0,e1,a,a,sy1", 100)!;
        var fight = Fight();
        var walled = fight with { Map = Open(Off(3, 0)) };
        var allied = Fight(Friend(2, Off(4, 0)), Enemy(Target, Off(2, 0)), Enemy(Other, Off(0, 2)));

        Assert.False(Keeps(pin, fight, Killed(fight, Target)));
        Assert.True(Keeps(pin, walled, Killed(walled, Target)));
        Assert.False(Keeps(mirror, fight, Killed(fight, Target)));
        Assert.True(Keeps(mirror, allied, Killed(allied, Target)));
        Assert.False(Keeps(mirror, allied, Killed(allied, Other)));
    }

    [Fact]
    public void LesPetitsDAbordKillWithTheLowestLevelAlone()
    {
        var small = TurnChallenge.Of("SK<,hc0,e1,a", 100)!;
        var fight = Fight(Friend(2, Off(0, -3)) with { Level = 50 }, Enemy(Target, Off(2, 0)));
        var low = fight.With(fight.Actor with { Level = 50 });
        var high = fight.With(fight.Actor with { Level = 51 });

        Assert.True(Keeps(small, low, Killed(low, Target)));
        Assert.False(Keeps(small, high, Killed(high, Target)));
        Assert.True(Keeps(small, high, Struck(high, Target)));
    }

    [Fact]
    public void AKillHangsOnWhatDealtIt()
    {
        var barbarian = TurnChallenge.Of(TurnChallenge.ByTheWeapon, 100)!;
        var clean = TurnChallenge.Of("Sd!0", 100)!;
        var fight = Fight();
        var dead = Killed(fight, Target);

        Assert.Null(barbarian.Cast(fight, dead, _earth, Spell, Off(0, 0)));
        Assert.NotNull(barbarian.Cast(fight, dead, _earth, WeaponBlows.SpellId, Off(0, 0)));
        Assert.NotNull(barbarian.Cast(fight, Struck(fight, Target), _earth, Spell, Off(0, 0)));
        Assert.Null(clean.Cast(fight, dead, _earth, Spell, Off(0, 0)));
        Assert.NotNull(clean.Cast(fight, dead, [], Spell, Off(0, 0)));
    }

    [Fact]
    public void IntouchableAndMystiqueRefuseWhatTheyForbid()
    {
        var untouched = TurnChallenge.Of("SD!hc0,e-1", 100)!;
        var mystic = TurnChallenge.Of("Tc=0,0", 0)!;
        var fight = Fight();

        Assert.False(Keeps(untouched, fight, Struck(fight, fight.ActorId)));
        Assert.True(Keeps(untouched, fight, Struck(fight, Target)));
        Assert.False(mystic.AllowsCast(fight, WeaponBlows.SpellId));
        Assert.True(mystic.AllowsCast(fight, Spell));
    }

    [Fact]
    public void ATurnsKillsAreHeldWithTheirCellsSummonsLeftOut()
    {
        var conqueror = TurnChallenge.Of("TD<1,hc0,k1", 100)!;
        var fight = Fight(Enemy(Target, Off(2, 0)), Enemy(Other, Off(0, 2)) with { SummonerId = Target });

        Assert.Equal([Off(2, 0)], conqueror.Cast(fight, Killed(fight, Target), _earth, Spell, Off(0, 0))?.KilledOn);
        Assert.Empty(conqueror.Cast(fight, Killed(fight, Other), _earth, Spell, Off(0, 0))!.KilledOn);
    }

    [Fact]
    public void ChallengesKeptTogetherBreakWithAnyOfThem()
    {
        var fight = Fight();
        var both = TurnChallenge.Together([TurnChallenge.Of("CK~1", 100)! with { TargetId = Target }, TurnChallenge.Of("SO=hc0,e1,d", 100)! with { TakenIds = [Other] }]);

        Assert.False(Keeps(both, fight, Killed(fight, Third)));
        Assert.False(Keeps(both, fight, Struck(fight, Other)));
        Assert.True(Keeps(both, fight, Killed(fight, Target)));
    }
}
