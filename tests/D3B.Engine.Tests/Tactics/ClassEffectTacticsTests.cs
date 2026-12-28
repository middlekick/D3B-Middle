using D3B.Data.Effects;
using D3B.Data.Monsters;
using D3B.Data.Spells;
using D3B.Engine.Criteria;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>The effects classes build their turns on, as the AI imagines them: halos, mirrored teleports, thefts, a summon in another's place (D632).</summary>
public sealed class ClassEffectTacticsTests
{
    private const int Chorus = 40;
    private const int Voice = 41;
    private const int Strike = 50;
    private const int Marked = 51;
    private const int Gears = 60;
    private const int Shrink = 70;
    private const int Theft = 80;
    private const int Doll = 90;
    private const int Transfer = 100;
    private const int Care = 110;
    private const int Ocre = 16;
    private const int Telefrag = 251;
    private const int Smallest = 7289;
    private const int Greatest = 7290;
    private const int Tree = 5894;
    private const int Mad = 5896;

    private static readonly SpellCatalog _spells = Catalog();

    private static readonly FightTactics _tactics = new(_spells, States(), new EffectCatalog(new ushort[] { 77, 90, 97, 108, 293, 405, 406, 950, 1105, 1106, 1160, 4072 }
        .Select(id => new Effect(id, 0, 0, '\0', id is 293 ? (byte)3 : (byte)2, id is 97 ? (sbyte)1 : (sbyte)-1, 0, 0, 0, 0, EffectProperties.UseInFight)).ToArray()), Monsters());

    /// <summary>
    /// Spell 40, as Chœur Cristallin: 41 cast on each fighter in the halo, a blow of 30, then 41 dispelled; 41 raises 40's base
    /// damage by 6. Spell 50, as Frappe de Xélor: the target mirrored by the caster, 51 cast on those that changed places, a blow of
    /// 20; 51 sets state 251. Spell 60, as Engrenage: a cross's fighters mirrored by its centre, then 51. Spell 70 takes 1 off the
    /// halo's size, spell 80 steals 2 MP, spell 90 turns monster 5894 into 5896, spell 100 gives a tenth of the caster's
    /// life, spell 110 heals 50.
    /// </summary>
    private static SpellCatalog Catalog()
    {
        string[] strings = ["a,A", "I", "a,A,ICH{11,16}", "a,A,T", "C", "A", "g,A", "a,F5894"];
        var point = Zone(SpellZoneShape.Point);
        var map = Zone(SpellZoneShape.WholeMap);
        var cross = Zone(SpellZoneShape.Cross);
        (int Spell, SpellEffect[] Effects)[] listed =
        [
            (Chorus, [Effect(1160, 2, Voice, 1, map), Effect(97, 5, 30, 30, point), Effect(406, 4, Voice, 0, point)]),
            (Voice, [Effect(293, 4, Chorus, 0, point) with { Value = 6, Duration = 1 }]),
            (Strike, [Effect(1105, 0, 0, 0, point), Effect(1160, 3, Marked, 1, map), Effect(97, 5, 20, 20, point)]),
            (Marked, [Effect(950, 0, 0, 0, point) with { Value = Telefrag, Duration = 1 }]),
            (Gears, [Effect(1106, 6, 0, 0, cross), Effect(1160, 3, Marked, 1, map)]),
            (Shrink, [Effect(4072, 4, 33276, 0, point) with { Value = 1 }]),
            (Theft, [Effect(77, 5, 2, 0, point) with { Duration = 1 }]),
            (Doll, [Effect(405, 7, Mad, 1, point)]),
            (Transfer, [Effect(90, 6, 10, 0, point)]),
            (Care, [Effect(108, 0, 50, 0, point)]),
        ];
        var first = 0;
        var levels = listed.Select(spell =>
        {
            var level = new SpellLevel { Id = 1000 + spell.Spell, SpellId = spell.Spell, Grade = 1, ApCost = 3, Range = 6, MaxStack = -1, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = first, EffectCount = (byte)spell.Effects.Length };

            first += spell.Effects.Length;

            return level;
        }).ToArray();
        Spell[] spells = [.. levels.Select((level, index) => new Spell { Id = level.SpellId, NameId = level.SpellId, FirstLevel = index, LevelCount = 1 })];

        return new SpellCatalog(spells, levels, levels.Select(level => level.Id).ToArray(), listed.SelectMany(spell => spell.Effects).ToArray(), Array.Empty<SpellPreviewZone>(), Array.Empty<int>(), strings,
            Array.Empty<SpellVariant>(), Array.Empty<SpellBomb>(), Array.Empty<SpellBombWall>());

        static SpellEffect Effect(ushort id, int mask, int num, int side, SpellZone zone)
        {
            return new SpellEffect { EffectId = id, TargetMask = mask, Triggers = 1, DiceNum = num, DiceSide = side, Zone = zone };
        }
    }

    private static MonsterCatalog Monsters()
    {
        var grade = new MonsterGrade { Grade = 1, Level = 1, StartingSpellLevelId = MonsterGrade.NoStartingSpell, Characteristics = new MonsterCharacteristics(), Bonus = new MonsterCharacteristics { LifePoints = 10 } };

        return new MonsterCatalog(new[] { new Monster { Id = Mad, Properties = MonsterProperties.CanPlay, FirstGrade = 0, GradeCount = 1 } }, new[] { grade }, Array.Empty<MonsterSpell>(), Array.Empty<byte>(),
            Array.Empty<MonsterRatio>(), Array.Empty<MonsterRace>(), Array.Empty<MonsterRace>());
    }

    private static Combatant Bearer(params int[] states)
    {
        return Caster() with { Life = 200, MaxLife = 200, States = [.. states], Buffs = [new HeldBuff(33265, 403, Ocre, CasterId: 1), new HeldBuff(33276, 4070, 2, 4, 1)] };
    }

    private static Combatant Foe(long id, int cell)
    {
        return Enemy(id, cell) with { Life = 300, MaxLife = 300, MonsterProperties = MonsterProperties.CanBePushed | MonsterProperties.CanSwitchPos };
    }

    private static ImaginedFight Cast(int spell, int cell, params Combatant[] fighters)
    {
        return _tactics.Imagination.Cast(new ImaginedFight { Map = Open(), Fighters = [.. fighters], ActorId = 1, Round = 1 }, Level(_spells, spell), cell);
    }

    [Fact]
    public void AHaloReachesAsFarAsTheStatesOfItsSizeSay()
    {
        // Measured on the captures of 28 December 2026: 1 cell in the least size's state, 3 in the greatest's, 2 otherwise.
        CriterionAnswer In(Combatant caster, int cells, string mask = "a,A,ICH{11,12,16}")
        {
            var target = Foe(-1, Off(cells, 0));

            return TargetMask.Parse(mask).Selects(caster, target, [caster, target]);
        }

        Assert.Equal((CriterionAnswer.True, CriterionAnswer.False), (In(Bearer(), 2), In(Bearer(), 3)));
        Assert.Equal((CriterionAnswer.True, CriterionAnswer.False), (In(Bearer(Smallest), 1), In(Bearer(Smallest), 2)));
        Assert.Equal((CriterionAnswer.True, CriterionAnswer.False), (In(Bearer(Greatest), 3), In(Bearer(Greatest), 4)));
        Assert.Equal((CriterionAnswer.False, CriterionAnswer.True), (In(Bearer(), 1, "A,ICH{11,12}"), In(Bearer(), 3, "A,ich16")));
    }

    [Fact]
    public void AHaloDetachedIsWhereItsBearerStands()
    {
        var caster = Bearer();
        var detached = caster with { Buffs = caster.Buffs.Add(new HeldBuff(33268, 404, Ocre, CasterId: 1)) };
        var bearer = Foe(-1, Off(6, 0)) with { Buffs = [new HeldBuff(33268, 403, Ocre, CasterId: 1)] };
        var beside = Foe(-2, Off(7, 0));
        Combatant[] fighters = [detached, bearer, beside];

        Assert.Equal(CriterionAnswer.True, TargetMask.Parse("A,ICH16").Selects(detached, beside, fighters));
        Assert.Equal(CriterionAnswer.False, TargetMask.Parse("C,ICH16").Selects(detached, detached, fighters));
        Assert.Equal(CriterionAnswer.True, TargetMask.Parse("a,A,HCH{16}").Selects(detached, bearer, fighters));
        Assert.Equal(CriterionAnswer.False, TargetMask.Parse("C,*HCH16").Selects(detached, detached, fighters));
    }

    [Fact]
    public void ACounterIsComparedAndAnUnfollowedOneIsUnknown()
    {
        CriterionAnswer Asked(string mask, params int[] states)
        {
            return TargetMask.Parse(mask).Selects(Bearer(states), Bearer(states), []);
        }

        Assert.Equal(CriterionAnswer.True, Asked("C,*Ct33276=2"));
        Assert.Equal(CriterionAnswer.False, Asked("C,*Ct33276!2"));
        Assert.Equal(CriterionAnswer.True, Asked("C,*Ct33276>2", Greatest));
        Assert.Equal(CriterionAnswer.True, Asked("C,*Ct33276<2", Smallest));
        Assert.Equal(CriterionAnswer.Unknown, Asked("C,*Ct33277=0"));
    }

    [Fact]
    public void ACounterLoweredShrinksTheHaloAndSetsItsState()
    {
        var once = Cast(Shrink, Middle, Bearer());

        Assert.Contains(Smallest, once.Actor.States);
        Assert.DoesNotContain(Greatest, Cast(Shrink, Middle, Bearer(Greatest)).Actor.States);
    }

    [Fact]
    public void ABlowCountsWhatItsCastGaveItsCasterBeforeIt()
    {
        // Two fighters in the halo, the caster and the enemy: 30 and twice 6, dispelled once dealt.
        var after = Cast(Chorus, Off(1, 0), Bearer(), Foe(-1, Off(1, 0)), Foe(-2, Off(4, 0)));

        Assert.Equal(300 - 42, after.Fighters[1].Life);
        Assert.Empty(after.Actor.Modifiers);
    }

    [Fact]
    public void AFighterMirroredByTheCasterChangesPlacesWithTheOneItFindsWhichMarksBoth()
    {
        var after = Cast(Strike, Off(2, 0), Bearer(), Foe(-1, Off(2, 0)), Foe(-2, Off(-2, 0)));

        Assert.Equal((Off(-2, 0), Off(2, 0)), (after.Fighters[1].Cell, after.Fighters[2].Cell));
        Assert.True(after.Fighters[1].HasState(Telefrag) && after.Fighters[2].HasState(Telefrag));
        Assert.False(after.Actor.HasState(Telefrag));
        Assert.Equal((280, 300), (after.Fighters[1].Life, after.Fighters[2].Life));
    }

    [Fact]
    public void AFighterMirroredOntoAFreeCellMovesUnmarkedAndOneThatCannotBeMovedStays()
    {
        var moved = Cast(Strike, Off(2, 0), Bearer(), Foe(-1, Off(2, 0))).Fighters[1];
        var kept = Cast(Strike, Off(2, 0), Bearer(), Foe(-1, Off(2, 0)) with { MonsterProperties = default }).Fighters[1];

        Assert.Equal((Off(-2, 0), false), (moved.Cell, moved.HasState(Telefrag)));
        Assert.Equal(Off(2, 0), kept.Cell);
    }

    [Fact]
    public void TwoFightersFacingEachOtherOverTheCellChangePlacesOnce()
    {
        var after = Cast(Gears, Off(3, 0), Bearer(), Foe(-1, Off(2, 0)), Foe(-2, Off(4, 0)));

        Assert.Equal((Off(4, 0), Off(2, 0)), (after.Fighters[1].Cell, after.Fighters[2].Cell));
        Assert.True(after.Fighters[1].HasState(Telefrag) && after.Fighters[2].HasState(Telefrag));
    }

    [Fact]
    public void ATheftGivesTheCasterWhatItTakes()
    {
        var after = Cast(Theft, Off(1, 0), Bearer() with { MovementPoints = 3 }, Foe(-1, Off(1, 0)) with { MovementPoints = 4 });

        Assert.Equal((5, 2), (after.Actor.MovementPoints, after.Fighters[1].MovementPoints));
    }

    [Fact]
    public void ATreeDiesAndItsDollComesOnItsCell()
    {
        var tree = new Combatant { Id = -10, Team = 0, Cell = Off(2, 0), Life = 50, MaxLife = 50, MonsterId = Tree, Grade = 1, SummonerId = 1 };
        var after = Cast(Doll, Off(2, 0), Bearer(), tree);

        Assert.False(after.Fighters[1].IsAlive);
        Assert.Equal((Mad, Off(2, 0), 1L), (after.Fighters[2].MonsterId, after.Fighters[2].Cell, after.Fighters[2].SummonerId));
    }

    [Fact]
    public void AShareOfLifeGivenIsTakenFromTheCaster()
    {
        var ally = Foe(2, Off(1, 0)) with { Team = 0, Life = 100 };
        var after = Cast(Transfer, Off(1, 0), Bearer(), ally);

        Assert.Equal((180, 120), (after.Actor.Life, after.Fighters[1].Life));
    }

    [Fact]
    public void AHealIsLessenedByTheShareItsTargetReceives()
    {
        // As a Marteau Brasillant leaves an enemy: 80 in a hundred of each heal.
        var after = Cast(Care, Off(1, 0), Bearer(), Foe(-1, Off(1, 0)) with { Life = 100, Buffs = [new HeldBuff(33217, 1159, 80)] });

        Assert.Equal(140, after.Fighters[1].Life);
    }
}
