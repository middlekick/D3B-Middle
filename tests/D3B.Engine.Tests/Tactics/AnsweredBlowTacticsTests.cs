using System.Collections.Immutable;
using D3B.Data.Effects;
using D3B.Data.Monsters;
using D3B.Data.Spells;
using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>What a monster gives back to who strikes it: the damage it sends back, the spells and boosts a blow sets off (D692).</summary>
public sealed class AnsweredBlowTacticsTests
{
    private const int Strike = 40;
    private const int Passive = 50;
    private const int Bite = 60;
    private const int SureStrike = 70;
    private const int Strength = 10;
    private const int BiteOnMelee = 11;
    private const int StrengthOnAny = 12;

    private static readonly SpellCatalog _spells = Catalog();

    private static readonly FightTactics _tactics = new(_spells, States(), new EffectCatalog(new Effect[]
    {
        new(97, 0, 0, '\0', 2, 1, 0, 0, 0, 0, EffectProperties.UseInFight),
        new(118, 0, Strength, '+', 0, 1, 0, 0, 0, 0, EffectProperties.UseInFight),
        new(1017, 0, 0, '\0', 0, 1, 0, 0, 0, 0, EffectProperties.UseInFight),
    }), new MonsterCatalog(Array.Empty<Monster>(), Array.Empty<MonsterGrade>(), Array.Empty<MonsterSpell>(), Array.Empty<byte>(), Array.Empty<MonsterRatio>(), Array.Empty<MonsterRace>(), Array.Empty<MonsterRace>()));

    /// <summary>
    /// Spell 40, an earth blow of 40 at range 1 to 4. Spell 50, a monster's passive: struck from beside it, it casts spell 60 on
    /// who struck it, and any damage gives it 100 strength. Spell 60, an earth blow of 90. Spell 70, an earth blow
    /// that is always critical.
    /// </summary>
    private static SpellCatalog Catalog()
    {
        string[] strings = ["A", "a,A", "I", "DM", "D"];
        var point = Zone(SpellZoneShape.Point);
        SpellLevel[] levels =
        [
            new SpellLevel { Id = 1000 + Strike, SpellId = Strike, Grade = 1, ApCost = 3, MinRange = 1, Range = 4, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 0, EffectCount = 1 },
            new SpellLevel { Id = 1000 + Passive, SpellId = Passive, Grade = 1, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 1, EffectCount = 2 },
            new SpellLevel { Id = 1000 + Bite, SpellId = Bite, Grade = 1, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 3, EffectCount = 1 },
            new SpellLevel { Id = 1000 + SureStrike, SpellId = SureStrike, Grade = 1, ApCost = 3, MinRange = 1, Range = 4, CriticalHitProbability = 100, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 4, EffectCount = 1, CriticalEffectCount = 1 },
        ];
        SpellEffect[] effects =
        [
            new SpellEffect { Uid = 1, EffectId = 97, TargetMask = 0, Triggers = 2, DiceNum = 40, DiceSide = 40, Zone = point },
            new SpellEffect { Uid = BiteOnMelee, EffectId = 1017, TargetMask = 1, Triggers = 3, DiceNum = Bite, DiceSide = 1, Duration = -1, Zone = point },
            new SpellEffect { Uid = StrengthOnAny, EffectId = 118, TargetMask = 1, Triggers = 4, DiceNum = 100, Duration = 2, Zone = point },
            new SpellEffect { Uid = 2, EffectId = 97, TargetMask = 0, Triggers = 2, DiceNum = 90, DiceSide = 90, Zone = point },
            new SpellEffect { Uid = 3, EffectId = 97, TargetMask = 0, Triggers = 2, DiceNum = 40, DiceSide = 40, Zone = point },
            new SpellEffect { Uid = 4, EffectId = 97, TargetMask = 0, Triggers = 2, DiceNum = 50, DiceSide = 50, Zone = point },
        ];
        Spell[] spells = [.. levels.Select((level, index) => new Spell { Id = level.SpellId, NameId = level.SpellId, FirstLevel = index, LevelCount = 1 })];

        return new SpellCatalog(spells, levels, levels.Select(level => level.Id).ToArray(), effects, Array.Empty<SpellPreviewZone>(), Array.Empty<int>(), strings,
            Array.Empty<SpellVariant>(), Array.Empty<SpellBomb>(), Array.Empty<SpellBombWall>());
    }

    private static ImaginedFight Struck(int distance, Func<Combatant, Combatant> monster)
    {
        var caster = Caster() with { ActionPoints = 10, Life = 200, MaxLife = 200 };
        var target = monster(Enemy(-1, Off(distance, 0)) with { Life = 300, MaxLife = 300, MonsterId = 5 });

        return _tactics.Imagination.Cast(new ImaginedFight { Map = Open(), Fighters = [caster, target], ActorId = 1, Round = 1 }, Level(_spells, Strike), Off(distance, 0));
    }

    private static Combatant Of(ImaginedFight fight, long id)
    {
        return fight.Fighters.First(fighter => fighter.Id == id);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void AMonsterSendsItsPointsBackAtAnyDistance(int distance)
    {
        var fight = Struck(distance, monster => monster with { Characteristics = monster.Characteristics.SetItem(FightCharacteristic.ReflectedDamage, 10) });

        Assert.Equal(200 - 10, Of(fight, 1).Life);
        Assert.Equal(300 - 40, Of(fight, -1).Life);
    }

    [Fact]
    public void ACriticalHitIsSentBackLessTheStrikersCriticalReduction()
    {
        var caster = Caster() with { Life = 200, MaxLife = 200, ActionPoints = 10, Characteristics = Caster().Characteristics.SetItem(FightCharacteristic.CriticalHits, 100).SetItem(FightCharacteristic.CriticalDamageReduction, -36).SetItem(FightCharacteristic.EarthResistPercent, 25) };
        var monster = Enemy(-1, Off(3, 0)) with { Life = 300, MaxLife = 300, MonsterId = 5 };
        var fight = new ImaginedFight { Map = Open(), Fighters = [caster, monster with { Characteristics = monster.Characteristics.SetItem(FightCharacteristic.ReflectedDamage, 10) }], ActorId = 1, Round = 1 };

        // 46 points less a quarter, as the Hyoactive Rat's were in the captures.
        Assert.Equal(200 - 34, Of(_tactics.Imagination.Cast(fight, Level(_spells, SureStrike), Off(3, 0)), 1).Life);
    }

    [Fact]
    public void AFighterThatIsNoMonsterSendsNothingBack()
    {
        var fight = Struck(1, monster => monster with { MonsterId = null, Characteristics = monster.Characteristics.SetItem(FightCharacteristic.ReflectedDamage, 10) });

        Assert.Equal(200, Of(fight, 1).Life);
    }

    [Theory]
    [InlineData(1, 200 - 90)]
    [InlineData(3, 200)]
    public void AMonsterThatBitesWhoStrikesFromBesideItDoesSoFromThereAlone(int distance, int left)
    {
        var fight = Struck(distance, monster => monster with { Buffs = [new HeldBuff(Passive, 1017, Bite, 1, -1, BiteOnMelee)] });

        Assert.Equal(left, Of(fight, 1).Life);
    }

    [Fact]
    public void ABlowThatMakesAMonsterStrongerIsForeseen()
    {
        var fight = Struck(3, monster => monster with { Buffs = [new HeldBuff(Passive, 118, 100, 0, -1, StrengthOnAny)] });

        Assert.Equal(100, Of(fight, -1).Characteristic(Strength));
    }

    [Theory]
    [InlineData(1, 300 - 20)]
    [InlineData(3, 300 - 40)]
    public void AShareTakenOfTheBlowsFromBesideLeavesTheOthersWhole(int distance, int left)
    {
        var fight = Struck(distance, monster => monster with { BlowShares = [new BlowShare(50, BlowTriggers.Melee)] });

        Assert.Equal(left, Of(fight, -1).Life);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void ACharacterTheAnswerWouldKillDoesNotStrikeFromBesideTheMonster(int movementPoints)
    {
        var caster = Caster() with { ActionPoints = 3, MovementPoints = movementPoints, Life = 80, MaxLife = 200, Dodge = 100 };
        var monster = Enemy(-1, Off(1, 0)) with { Life = 300, MaxLife = 300, MonsterId = 5, Buffs = [new HeldBuff(Passive, 1017, Bite, 1, -1, BiteOnMelee)] };
        var fight = new ImaginedFight { Map = Open(), Fighters = [caster, monster], ActorId = 1, Round = 1 };
        var knowledge = new FightKnowledge { Spells = ImmutableDictionary<long, ImmutableArray<SpellLevel>>.Empty.Add(1, [Level(_spells, Strike)]).Add(-1, []) };
        var limits = TurnSearchLimits.Default with { Budget = TimeSpan.FromSeconds(30) };

        var plan = _tactics.Plan(fight, knowledge, TacticWeights.Default, limits).Actions.Select(action => action.SpellId).ToList();

        // With room to step back it does and strikes from there; without, it keeps its blow.
        Assert.Equal(movementPoints > 0, plan.Contains(Strike));

        // The same monster without its answer is struck from where the character stands.
        var harmless = fight with { Fighters = [caster, monster with { Buffs = [] }] };

        Assert.Contains(Strike, _tactics.Plan(harmless, knowledge, TacticWeights.Default, limits).Actions.Select(action => action.SpellId));
    }

    [Fact]
    public void TheTriggersOfAnEffectNameTheBlowsItWaitsFor()
    {
        Assert.Equal(BlowTriggers.Melee | BlowTriggers.Fire, Blows.Read("DM|DF"));
        Assert.Equal(BlowTriggers.None, Blows.Read("TB|X"));
    }
}
