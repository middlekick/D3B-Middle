using System.Collections.Immutable;
using System.Globalization;
using D3B.Data.Spells;
using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Engine.Maps;

namespace D3B.Engine.Tactics;

/// <summary>A challenge the fighter playing keeps on its turn: its movement points, its casts, where it ends them (D466), what it strikes and kills (D497).</summary>
/// <remarks>
/// <para>
/// The owner's list (D466), read from the client's completion criteria (client.md): Zombie, Statue, Nomade, Versatile,
/// Collant, Misanthrope, Prudent, Raser les murs, De la même lignée, La diagonale du plein, En ligne de mire and Pas vu pas
/// pris, 49% of the 2,976 fights captured; then (D497) Hardi, Élémentaire, Sans-cœur, Premier, Dernier, Élitiste, Tueur à
/// gages, Tueur à vue, Cruel, Ordonné and Focus, which <see cref="Cast"/> judges cast by cast. A search keeps it
/// (<see cref="FightTactics.Plan"/>) only while the turn it costs stays under <see cref="MostLoss"/>.
/// </para>
/// <para>
/// Then the harder ones (D633), which a profile asks for: Imprévisible, Duel, Partage, Chacun son monstre, Conquérant, J'en ai
/// fait un pin's and Les petits d'abord; Économe, Barbare, Blitzkrieg, Deux pour le prix d'un, Doume, Mains propres, Miroir
/// and Intouchable; and the achievements of the dungeons' bosses, whose criteria name the boss or the effects never to cast.
/// A fight holds up to four challenges, each played for with <see cref="Also"/>.
/// </para>
/// <para>
/// The movement points used are those the fighter began its turn with, as the knowledge gives them, less those it holds: a
/// fighter that gained or lost some through a spell is judged on what it holds, and Nomade's partial escape, a walk away from
/// an enemy that takes more than its cells, is not foreseen.
/// </para>
/// </remarks>
public sealed record TurnChallenge
{
    /// <summary>The criterion of Barbare as the AI reads it: the client's, <c>Ma=1</c>, is also that of every challenge only the server knows how to judge.</summary>
    public const string ByTheWeapon = "Ma=1,weapon";

    /// <summary>Gets how much the challenge asks.</summary>
    public ChallengeDifficulty Difficulty { get; init; }

    /// <summary>Gets another challenge the turn keeps with this one, and so on; null for none.</summary>
    public TurnChallenge? Also { get; init; }

    /// <summary>Gets what winning it adds to the reward, 1 for as much again.</summary>
    public double Bonus { get; init; }

    /// <summary>Gets what the challenge asks of the movement points used.</summary>
    public TurnMovement Movement { get; init; }

    /// <summary>Gets whether each spell, the weapon's blow among them, is cast at most once a turn: Versatile.</summary>
    public bool EachActionOnce { get; init; }

    /// <summary>Gets whether each spell, the weapon's blow among them, is cast at most once a fight: Économe.</summary>
    public bool EachActionOnceAFight { get; init; }

    /// <summary>Gets whether every enemy struck dies before its turn begins, the turn leaving none hurt: Blitzkrieg.</summary>
    /// <remarks>An ally that plays before the enemy could finish it: the turn does not count on it.</remarks>
    public bool LeavesNoneHurt { get; init; }

    /// <summary>Gets whether no ally loses life to the fighter playing: what Intouchable asks of its casts, the enemies' blows being theirs.</summary>
    public bool HurtsNoAlly { get; init; }

    /// <summary>Gets the effects no cast may have, such as those that take the enemies' MP: Circulez !, Liberté and Temps qui court.</summary>
    public ImmutableArray<int> ForbiddenEffects { get; init; } = [];

    /// <summary>Gets the spells that have one of <see cref="ForbiddenEffects"/>, or that the challenge refuses by themselves, as the weapon's blow for Mystique.</summary>
    public ImmutableHashSet<int> ForbiddenSpells { get; init; } = [];

    /// <summary>Gets where the turn ends.</summary>
    public TurnEnd End { get; init; }

    /// <summary>Gets which enemies the fighter playing may kill.</summary>
    public ChallengeKills Kills { get; init; }

    /// <summary>Gets what the turn owes once it killed an enemy.</summary>
    public TurnKills TurnKills { get; init; }

    /// <summary>Gets the cells the enemies the turn killed stood on, their summons left out.</summary>
    public ImmutableArray<int> KilledOn { get; init; } = [];

    /// <summary>Gets the allies that killed an enemy so far, which <see cref="ChallengeKills.LeavingAlliesTheirs"/> asks of.</summary>
    public ImmutableHashSet<long> KillerIds { get; init; } = [];

    /// <summary>Gets the enemies another ally struck so far, which <see cref="ChallengeStrikes.NotAnAllys"/> leaves to it.</summary>
    public ImmutableHashSet<long> TakenIds { get; init; } = [];

    /// <summary>Gets which enemies the fighter playing may strike.</summary>
    public ChallengeStrikes Strikes { get; init; }

    /// <summary>Gets the enemy the server named the challenge's target, null when it names none.</summary>
    public long? TargetId { get; init; }

    /// <summary>Gets the monster the criterion itself names as the target, a dungeon's boss, null when the server names it.</summary>
    public int? TargetMonsterId { get; init; }

    /// <summary>Gets whether the fighter strikes in one element the whole fight, the one its first blow struck in: Élémentaire.</summary>
    public bool SameElement { get; init; }

    /// <summary>Gets the element the fighter's first blow bound it to, null before it struck.</summary>
    public EffectElement? Element { get; init; }

    /// <summary>Gets whether the fighter heals no ally but itself: Sans-cœur.</summary>
    public bool NoHealOnAllies { get; init; }

    /// <summary>Gets the enemy Focus holds the fighters of the side to, struck and alive; null when none is.</summary>
    public long? FocusId { get; init; }

    /// <summary>Gets the cell the fighter playing began its turn on, which Statue's turn ends on; null when not known.</summary>
    /// <remarks>A jump, a teleport or a push of its own spell moves the fighter with its movement points whole.</remarks>
    public int? StartCell { get; init; }

    /// <summary>Gets the most of the turn's gain the challenge may cost, from 0 to 1, or more once the turn played for it.</summary>
    /// <remarks>
    /// The owner's choice (D497, after D466's half): three quarters of what keeps the reward a minute the same. A challenge won
    /// adds its bonus b to the fight's reward, so a fight slower by a share l of its pace still earns as much a minute while
    /// l ≤ b / (1 + b); less than all of it, since a challenge is lost at the first turn that breaks it, so that a costly turn
    /// may be paid for nothing.
    /// </remarks>
    public double MostLoss { get; init; }

    /// <summary>Gets the share of the fight still to win, from 0 to 1, which <see cref="Nearing"/> raised the price for.</summary>
    public double FightLeft { get; init; } = 1;

    /// <summary>Gets what the turn's first plan gained on ending the turn then, which the price is a share of to the turn's end (D639).</summary>
    public double TurnGain { get; init; }

    /// <summary>Gets whether a tackle loses the challenge: Nomade, whose criterion counts the points a tackle takes (D639).</summary>
    public bool Untackled { get; init; }

    /// <summary>Gets whether a tackle loses the challenge or one kept with it.</summary>
    internal bool IsLostTackled => Untackled || Also?.IsLostTackled is true;

    /// <summary>Gets whether the challenge or one kept with it asks for movement points, which a blow that ends the fight leaves unspent.</summary>
    internal bool AsksToWalk => Movement is TurnMovement.OnePoint or TurnMovement.AllPoints || Also?.AsksToWalk is true;

    /// <summary>Gets whether the challenge or one kept with it asks for every movement point.</summary>
    internal bool AsksForEveryPoint => Movement is TurnMovement.AllPoints || Also?.AsksForEveryPoint is true;

    /// <summary>Gets the challenge a completion criterion asks, when it asks only of the turns.</summary>
    /// <param name="completion">The criterion, as the client writes it.</param>
    /// <param name="bonus">What winning it adds to the reward, in percent, as the server said.</param>
    /// <returns>The challenge; null when the criterion is not one the AI keeps.</returns>
    public static TurnChallenge? Of(string? completion, int bonus)
    {
        var challenge = completion switch
        {
            "TM=1,0" => new TurnChallenge { Movement = TurnMovement.OnePoint },
            "Tm<1,0" => new TurnChallenge { Movement = TurnMovement.Still },
            "TM=m,0&TT=0,0" => new TurnChallenge { Movement = TurnMovement.AllPoints, Untackled = true },
            "SAt0" => new TurnChallenge { EachActionOnce = true },
            "TD<2,hc0,hc0" => new TurnChallenge { End = TurnEnd.BesideAnAlly },
            "TD>1,hc0,hc0" => new TurnChallenge { End = TurnEnd.AwayFromAllies },
            "TD>1,hc0,e1" => new TurnChallenge { End = TurnEnd.AwayFromEnemies },
            "TD<2,hc0,e1" => new TurnChallenge { End = TurnEnd.BesideAnEnemy },
            "TD<2,hc0,whb" => new TurnChallenge { End = TurnEnd.BesideAnObstacle },
            "SP=te,l,hc0,hc0" => new TurnChallenge { End = TurnEnd.InLineWithAnAlly },
            "SP=te,d,hc0,hc0" => new TurnChallenge { End = TurnEnd.InDiagonalWithAnAlly },
            "SV=te,hc0,e1,s1,a" => new TurnChallenge { End = TurnEnd.InSightOfAnEnemy },
            "SV=te,hc0,e1,s0,v" => new TurnChallenge { End = TurnEnd.OutOfEnemiesSight },
            "CK~1" => new TurnChallenge { Kills = ChallengeKills.TargetFirst },
            "Ck~1" => new TurnChallenge { Kills = ChallengeKills.TargetLast },
            "SL<1" => new TurnChallenge { Kills = ChallengeKills.LowestLevelFirst },
            "SL>1" => new TurnChallenge { Kills = ChallengeKills.HighestLevelFirst },
            "CC=e0,m1,k,k" => new TurnChallenge { Kills = ChallengeKills.TargetOnly },
            "SC=hc0,e,s" => new TurnChallenge { SameElement = true },
            "SO!e0,hc0,h" => new TurnChallenge { NoHealOnAllies = true },
            "CK~!,1" => new TurnChallenge { Strikes = ChallengeStrikes.TargetOnly },
            "SF=1" => new TurnChallenge { Strikes = ChallengeStrikes.OneAtATime },
            "CO=e0,m1,tk,n" => new TurnChallenge { Strikes = ChallengeStrikes.NearestOnly },
            "CC=e0,m1,gk,d" => Medium with { Strikes = ChallengeStrikes.DesignatedOnly },
            "SO=hc0,e1,d" => Medium with { Strikes = ChallengeStrikes.NotAnAllys },
            "Sk>0,1" => Medium with { Kills = ChallengeKills.LeavingAlliesTheirs },
            "Sk>0,1&SO=hc0,e1,d" => Medium with { Kills = ChallengeKills.LeavingAlliesTheirs, Strikes = ChallengeStrikes.NotAnAllys },
            "TD<1,hc0,k1" => Medium with { TurnKills = TurnKills.EndsOnOne },
            "SK<2,hc0,e1,a,whb" => Medium with { Kills = ChallengeKills.BesideAnObstacle },
            "SK<,hc0,e1,a" => Medium with { Kills = ChallengeKills.ByTheLowestLevel },
            "SAg0" => Hard with { EachActionOnceAFight = true },
            ByTheWeapon => Hard with { Kills = ChallengeKills.ByTheWeapon },
            "SW<1,1" => Hard with { LeavesNoneHurt = true },
            "TK~2,e0,e1,te" => Hard with { TurnKills = TurnKills.Two },
            "TK~a,e0,e1,gt" => Hard with { TurnKills = TurnKills.All },
            "Sd!0" => Hard with { Kills = ChallengeKills.ByNoBlow },
            "SK=,e0,e1,a,a,sy1" => Hard with { Kills = ChallengeKills.BeforeAnAlly },
            "SD!hc0,e-1" => Hard with { HurtsNoAlly = true },
            "Tc=0,0" => Medium with { ForbiddenSpells = [WeaponBlows.SpellId] },
            { } named when named.StartsWith("CK#", StringComparison.Ordinal) && MonsterOf(named) is { } first => new TurnChallenge { Kills = ChallengeKills.TargetFirst, TargetMonsterId = first },
            { } named when named.StartsWith("Ck#", StringComparison.Ordinal) && MonsterOf(named) is { } last => new TurnChallenge { Kills = ChallengeKills.TargetLast, TargetMonsterId = last },
            { } refused when refused.StartsWith("Ta=0,", StringComparison.Ordinal) && EffectsOf(refused) is { IsEmpty: false } effects => Medium with { ForbiddenEffects = effects },
            _ => null,
        };

        var share = Math.Max(0, bonus) / 100.0;

        return challenge is null ? null : challenge with { Bonus = share, MostLoss = PriceOf(share) };
    }

    /// <summary>Gets several challenges as one, each kept, at the price of all their bonuses together.</summary>
    /// <param name="challenges">The challenges, at least one.</param>
    /// <returns>The challenge that keeps them all, at any price once one of them is.</returns>
    public static TurnChallenge Together(IReadOnlyList<TurnChallenge> challenges)
    {
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentOutOfRangeException.ThrowIfZero(challenges.Count);

        if (challenges.Count is 1)
            return challenges[0];

        TurnChallenge? together = null;

        for (var index = challenges.Count - 1; index >= 0; index--)
            together = challenges[index] with { Also = together };

        var price = challenges.Any(challenge => double.IsPositiveInfinity(challenge.MostLoss)) ? double.PositiveInfinity : Raised(PriceOf(challenges.Sum(challenge => challenge.Bonus)), challenges[0].FightLeft);

        return together! with { MostLoss = price };
    }

    private static TurnChallenge Medium { get; } = new() { Difficulty = ChallengeDifficulty.Medium };

    private static TurnChallenge Hard { get; } = new() { Difficulty = ChallengeDifficulty.Hard };

    // The share of what a cast takes from an enemy that its roll may add (D641): of the 72 left with less, 16 died, and none of the
    // 2,342 left with more.
    private const double RollMargin = 0.1;

    // The most a turn's gain a raised price takes, so that a turn always goes on: chosen, not measured.
    private const double MostRaised = 0.9;

    private static double Raised(double price, double left)
    {
        return double.IsPositiveInfinity(price) ? price : Math.Min(price / Math.Clamp(left, 0.01, 1), Math.Max(price, MostRaised));
    }

    private static double PriceOf(double share)
    {
        return 0.75 * share / (1 + share);
    }

    // "CK#4051,1": the boss an achievement names, where the fights' own challenges leave the target to the server.
    private static int? MonsterOf(string criterion)
    {
        var end = criterion.IndexOf(',', StringComparison.Ordinal);

        return end > 3 && int.TryParse(criterion.AsSpan(3, end - 3), NumberStyles.None, CultureInfo.InvariantCulture, out var monster) ? monster : null;
    }

    // "Ta=0,77,1&Ta=0,127,1": the effects no cast may try, none read when a term is not one of them.
    private static ImmutableArray<int> EffectsOf(string criterion)
    {
        var effects = ImmutableArray.CreateBuilder<int>();

        foreach (var term in criterion.Split('&'))
        {
            if (term.Split(',') is not ["Ta=0", var id, "1"] || !int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var effect))
                return [];

            effects.Add(effect);
        }

        return effects.ToImmutable();
    }

    private static int Used(ImaginedFight fight, FightKnowledge knowledge, int movementPointsLeft)
    {
        var start = knowledge.TurnPoints.TryGetValue(fight.ActorId, out var points) ? points.MovementPoints : fight.Actor.MovementPoints;

        return start - movementPointsLeft;
    }

    private static IEnumerable<int> Others(ImaginedFight fight, Combatant actor, bool ally)
    {
        // Every living fighter of the side, its summons among them: the challenges speak of the allied fighters.
        foreach (var fighter in fight.Fighters)
        {
            if (fighter.Id != actor.Id && fighter.IsAlive && fighter.Cell is not Combatant.NoCell && (fighter.Team == actor.Team) == ally)
                yield return fighter.Cell;
        }
    }

    private static bool BesideAnObstacle(FightMap map, int cell)
    {
        // The client's description (D466): holes and the map's edges are obstacles too, so any cell beside that is not walked on.
        for (var direction = 1; direction < 8; direction += 2)
        {
            var next = MapGeometry.Neighbour(cell, direction);

            if (next < 0 || !map.IsWalkable(next))
                return true;
        }

        return false;
    }

    private static bool InLine(int from, int to)
    {
        var (a, b) = (MapGeometry.PointOf(from), MapGeometry.PointOf(to));

        return from != to && (a.X == b.X || a.Y == b.Y);
    }

    private static bool InDiagonal(int from, int to)
    {
        var (a, b) = (MapGeometry.PointOf(from), MapGeometry.PointOf(to));

        return from != to && Math.Abs(a.X - b.X) == Math.Abs(a.Y - b.Y);
    }

    private static bool InSight(ImaginedFight fight, Combatant actor)
    {
        var occupied = default(CellSet);

        foreach (var fighter in fight.Fighters)
        {
            if (fighter.IsAlive && fighter.Cell is not Combatant.NoCell)
                occupied.Add(fighter.Cell);
        }

        foreach (var enemy in fight.Fighters)
        {
            if (enemy.IsAlive && enemy.IsVisible && enemy.Team != actor.Team && enemy.Cell is not Combatant.NoCell && LineOfSight.IsClear(fight.Map, occupied, enemy.Cell, actor.Cell))
                return true;
        }

        return false;
    }

    /// <summary>Gets the challenge once a plan of the turn kept it: kept at any price for the rest of the turn.</summary>
    /// <returns>The challenge, its price without bound.</returns>
    /// <remarks>
    /// The review's finding (D466): weighed again at each of the turn's searches, the price falls with what is left of the
    /// turn to gain, so that the walk that ends a turn kept so far would leave it, the turn paid for nothing.
    /// </remarks>
    public TurnChallenge KeptThisTurn()
    {
        return this with { MostLoss = double.PositiveInfinity };
    }

    /// <summary>Gets the challenge at its price as the fight nears its end (D639).</summary>
    /// <param name="left">The share of the fight still to win, from 0 to 1: the enemies' life.</param>
    /// <returns>The challenge, its price over that share, nine tenths of the turn's gain at most.</returns>
    /// <remarks>
    /// The bonus pays for the whole fight, and only the turns left cost anything more: a challenge held for nine turns out of
    /// ten may cost its last one ten times what it may cost the first.
    /// </remarks>
    public TurnChallenge Nearing(double left)
    {
        return this with { MostLoss = Raised(MostLoss, left), FightLeft = left };
    }

    /// <summary>Tells whether a fight is won: it holds enemies and none is alive but summons, which die with their masters.</summary>
    /// <param name="fight">The fight.</param>
    /// <returns>Whether nothing more is played, no walk among it.</returns>
    internal static bool IsWon(ImaginedFight fight)
    {
        var team = fight.Actor.Team;

        return fight.Fighters.Any(fighter => fighter.Team != team) && !Enemies(fight).Any(enemy => !enemy.IsSummon);
    }

    /// <summary>Gets the challenge with the spells that have an effect it forbids, among those the fighter playing casts.</summary>
    /// <param name="levels">The levels the fighter casts.</param>
    /// <param name="spells">The pack's spells.</param>
    /// <returns>The challenge, which refuses them; itself when it forbids no effect.</returns>
    /// <remarks>A spell's own effects alone: one a cast triggers in turn is not looked for.</remarks>
    public TurnChallenge Refusing(IEnumerable<SpellLevel> levels, SpellCatalog spells)
    {
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(spells);

        if (ForbiddenEffects.IsEmpty)
            return this;

        var refused = ForbiddenSpells.ToBuilder();

        foreach (var level in levels)
        {
            foreach (var effect in spells.EffectsOf(level))
            {
                if (ForbiddenEffects.Contains(effect.EffectId))
                    refused.Add(level.SpellId);
            }
        }

        return this with { ForbiddenSpells = refused.ToImmutable() };
    }

    /// <summary>Tells whether the fighter playing may cast a level now and keep the challenge.</summary>
    /// <param name="fight">The fight as it stands.</param>
    /// <param name="spellId">The level's spell.</param>
    /// <returns>Whether the cast keeps it.</returns>
    public bool AllowsCast(ImaginedFight fight, int spellId)
    {
        ArgumentNullException.ThrowIfNull(fight);

        return (!EachActionOnce || fight.History.CastsIn(spellId, fight.Round) is 0)
            && (!EachActionOnceAFight || !fight.History.LastRounds.ContainsKey(spellId))
            && !ForbiddenSpells.Contains(spellId)
            && Also?.AllowsCast(fight, spellId) is not false;
    }

    /// <summary>Gets the challenge once the fighter playing cast: as it stands after the cast, or null when the cast broke it.</summary>
    /// <param name="before">The fight before the cast, the fighter on the cell it casts from.</param>
    /// <param name="after">The fight once the cast is imagined.</param>
    /// <param name="elements">The elements the cast strikes in.</param>
    /// <param name="spellId">The spell cast, <see cref="WeaponBlows.SpellId"/> for the weapon's blow.</param>
    /// <param name="cell">The cell the spell is cast on, which the enemies it kills at once die from the nearest to (D641).</param>
    /// <returns>The challenge after the cast; null when broken, or when one kept with it is.</returns>
    /// <remarks>An enemy the cast leaves so little life that its roll may kill it breaks the challenge when its death would.</remarks>
    public TurnChallenge? Cast(ImaginedFight before, ImaginedFight after, IReadOnlyCollection<EffectElement> elements, int spellId, int cell)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(elements);

        if (Also is null)
            return CastAlone(before, after, elements, spellId, cell);

        return Also.Cast(before, after, elements, spellId, cell) is { } also && CastAlone(before, after, elements, spellId, cell) is { } alone ? alone with { Also = also } : null;
    }

    private TurnChallenge? CastAlone(ImaginedFight before, ImaginedFight after, IReadOnlyCollection<EffectElement> elements, int spellId, int cell)
    {
        // The free search is watched, never held (D497): a cast it makes that the challenge refuses breaks it here.
        if ((EachActionOnceAFight && before.History.LastRounds.ContainsKey(spellId)) || ForbiddenSpells.Contains(spellId))
            return null;

        var killed = new List<Combatant>();
        var struck = new List<Combatant>();
        var spared = new List<Combatant>();

        foreach (var enemy in Enemies(before))
        {
            var now = after.Find(enemy.Id);

            if (now is not { IsAlive: true })
                killed.Add(enemy);

            if (now is not { IsAlive: true } || now.Life < enemy.Life)
                struck.Add(enemy);

            if (now is { IsAlive: true } && now.Life < RollMargin * (enemy.Life - now.Life))
                spared.Add(enemy);
        }

        if (!KillsAllowed(before, killed, elements, spellId, cell) || (spared.Count > 0 && !KillsAllowed(before, [.. killed, .. spared], elements, spellId, cell)) || !StrikesAllowed(before, struck) || (NoHealOnAllies && HealsAnAlly(before, after)) || (HurtsNoAlly && HurtsAnAlly(before, after)))
            return null;

        if (TurnKills is not TurnKills.Free && killed.Exists(enemy => !enemy.IsSummon))
            return this with { KilledOn = [.. KilledOn, .. killed.Where(enemy => !enemy.IsSummon).Select(enemy => enemy.Cell)] };

        // Bubble's reading, the client's text alike: neutral is an element, and a cast striking in two breaks it.
        if (SameElement && struck.Count > 0 && elements.Count > 0)
        {
            var element = elements.First();

            if (elements.Count > 1 || (Element is { } bound && bound != element))
                return null;

            return this with { Element = element };
        }

        // Focus holds the side to the enemy struck until it is dead.
        if (Strikes is ChallengeStrikes.OneAtATime)
        {
            var focus = FocusId is { } id && before.Find(id) is { IsAlive: true } ? id : struck.Count > 0 ? struck[0].Id : (long?)null;

            return this with { FocusId = focus is { } held && after.Find(held) is { IsAlive: true } ? held : null };
        }

        // Tueur à vue's next target is the enemy nearest the fighter once its target is dead, as the server names it.
        if (Strikes is ChallengeStrikes.NearestOnly && TargetId is { } target && after.Find(target) is not { IsAlive: true })
            return this with { TargetId = Nearest(after)?.Id };

        return this;
    }

    private bool StrikesAllowed(ImaginedFight before, List<Combatant> struck)
    {
        if (Strikes is ChallengeStrikes.Free || struck.Count is 0)
            return true;

        if (Strikes is ChallengeStrikes.OneAtATime)
            return FocusId is { } focus && before.Find(focus) is { IsAlive: true } ? struck.TrueForAll(enemy => enemy.Id == focus) : struck.Count is 1;

        if (Strikes is ChallengeStrikes.NotAnAllys)
            return struck.TrueForAll(enemy => !TakenIds.Contains(enemy.Id));

        // Dead, the target still binds the turn: the server names the next once it is told of the death.
        if (Strikes is ChallengeStrikes.DesignatedOnly)
            return TargetId is not { } designated || struck.TrueForAll(enemy => enemy.Id == designated);

        var target = TargetId is { } id && before.Find(id) is { IsAlive: true } living ? living : null;

        if (target is null && Strikes is ChallengeStrikes.NearestOnly)
            target = Nearest(before);

        return target is null || struck.TrueForAll(enemy => enemy.Id == target.Id);
    }

    private static bool HealsAnAlly(ImaginedFight before, ImaginedFight after)
    {
        var actor = before.Actor;

        foreach (var ally in before.Fighters)
        {
            if (ally.Id != actor.Id && ally.Team == actor.Team && ally.IsAlive && after.Find(ally.Id) is { } now && now.Life > ally.Life)
                return true;
        }

        return false;
    }

    private static bool HurtsAnAlly(ImaginedFight before, ImaginedFight after)
    {
        var team = before.Actor.Team;

        return before.Fighters.Any(ally => ally.Team == team && ally.IsAlive && !ally.IsSummon && (after.Find(ally.Id) is not { IsAlive: true } now || now.Life < ally.Life));
    }

    private static bool BeforeAnAlly(ImaginedFight fight, int cell)
    {
        // As far behind the enemy as the fighter playing stands before it, on the line through both.
        var actor = fight.Actor;

        if (cell is Combatant.NoCell || actor.Cell is Combatant.NoCell)
            return false;

        var (from, at) = (MapGeometry.PointOf(actor.Cell), MapGeometry.PointOf(cell));

        return MapGeometry.TryGetCell(new MapPoint((2 * at.X) - from.X, (2 * at.Y) - from.Y), out var behind) && fight.On(behind) is { } ally && ally.Team == actor.Team && ally.Id != actor.Id;
    }

    private static Combatant? Nearest(ImaginedFight fight)
    {
        var cell = fight.Actor.Cell;

        return cell is Combatant.NoCell ? null : Enemies(fight).Where(enemy => enemy.Cell is not Combatant.NoCell).MinBy(enemy => MapGeometry.Distance(cell, enemy.Cell));
    }

    private bool KillsAllowed(ImaginedFight before, List<Combatant> killed, IReadOnlyCollection<EffectElement> elements, int spellId, int cell)
    {
        if (killed.Count is 0)
            return true;

        // The enemies' summons are left out, as Bubble leaves them, the kills' order asking of the fight's own enemies.
        killed = [.. killed.Where(enemy => enemy.SummonerId is null).OrderBy(enemy => ReachOf(cell, enemy.Cell))];

        if (killed.Count is 0)
            return true;

        var survivors = Enemies(before).Where(enemy => enemy.SummonerId is null && !killed.Exists(dead => dead.Id == enemy.Id)).ToList();

        switch (Kills)
        {
            case ChallengeKills.LowestLevelFirst:
                return Ascends(killed.Concat(survivors.OrderBy(enemy => enemy.Level).Take(1)).Select(enemy => enemy.Level));
            case ChallengeKills.HighestLevelFirst:
                return Ascends(killed.Concat(survivors.OrderByDescending(enemy => enemy.Level).Take(1)).Select(enemy => -enemy.Level));
            case ChallengeKills.BesideAnObstacle:
                return killed.TrueForAll(enemy => enemy.Cell is not Combatant.NoCell && BesideAnObstacle(before.Map, enemy.Cell));
            case ChallengeKills.BeforeAnAlly:
                return killed.TrueForAll(enemy => BeforeAnAlly(before, enemy.Cell));
            case ChallengeKills.ByTheLowestLevel:
                return !Allies(before).Any(ally => ally.Level < before.Actor.Level);
            case ChallengeKills.ByTheWeapon:
                return spellId is WeaponBlows.SpellId;
            case ChallengeKills.ByNoBlow:
                return elements.Count is 0;
            case ChallengeKills.LeavingAlliesTheirs:
                return survivors.Count >= Allies(before).Count(ally => !KillerIds.Contains(ally.Id));
        }

        var named = TargetId is { } id && before.Find(id) is { IsAlive: true };

        if (Kills is ChallengeKills.TargetOnly)
            return named && killed.TrueForAll(enemy => enemy.Id == TargetId);

        // A target the server named that is gone asks nothing more.
        if (TargetId is not { } target || before.Find(target) is not { IsAlive: true })
            return true;

        return Kills switch
        {
            ChallengeKills.TargetFirst => killed[0].Id == target,
            ChallengeKills.TargetLast => !killed.Exists(enemy => enemy.Id == target) || (survivors.Count is 0 && killed[^1].Id == target),
            _ => true,
        };
    }

    private static bool Ascends(IEnumerable<int> values)
    {
        var last = int.MinValue;

        foreach (var value in values)
        {
            if (value < last)
                return false;

            last = value;
        }

        return true;
    }

    // Measured (D641): the enemies a cast kills at once die from the nearest to its cell, 51 pairs of 51, and as near
    // clockwise from the north-east, 32 of 32.
    private static (int Distance, double Turn) ReachOf(int from, int cell)
    {
        if (from is Combatant.NoCell || cell is Combatant.NoCell)
            return (int.MaxValue, 0);

        var (a, b) = (MapGeometry.PointOf(from), MapGeometry.PointOf(cell));
        var turn = Math.Atan2(b.X - a.X, b.Y - a.Y);

        return (MapGeometry.Distance(from, cell), turn < 0 ? turn + (2 * Math.PI) : turn);
    }

    private static IEnumerable<Combatant> Allies(ImaginedFight fight)
    {
        var actor = fight.Actor;

        return fight.Fighters.Where(fighter => fighter.Team == actor.Team && fighter.Id != actor.Id && fighter.IsAlive && !fighter.IsSummon);
    }

    private static IEnumerable<Combatant> Enemies(ImaginedFight fight)
    {
        var team = fight.Actor.Team;

        return fight.Fighters.Where(fighter => fighter.Team != team && fighter.IsAlive);
    }

    /// <summary>Tells whether the fighter playing may walk on its way to a cast, holding some movement points once there.</summary>
    /// <param name="fight">The fight as it stands.</param>
    /// <param name="knowledge">What the AI knows, the points the fighter began its turn with.</param>
    /// <param name="movementPointsLeft">The movement points left once it walked.</param>
    /// <returns>Whether the walk keeps the challenge.</returns>
    public bool AllowsWalk(ImaginedFight fight, FightKnowledge knowledge, int movementPointsLeft)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(knowledge);

        return Also?.AllowsWalk(fight, knowledge, movementPointsLeft) is not false && Movement switch
        {
            TurnMovement.Still => false,
            TurnMovement.OnePoint => Used(fight, knowledge, movementPointsLeft) <= 1,
            _ => true,
        };
    }

    /// <summary>Tells whether a turn ended as a fight stands keeps the challenge.</summary>
    /// <param name="fight">The fight as the turn ends.</param>
    /// <param name="knowledge">What the AI knows, the points the fighter began its turn with.</param>
    /// <returns>Whether the challenge is kept.</returns>
    public bool IsKept(ImaginedFight fight, FightKnowledge knowledge)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(knowledge);

        var actor = fight.Actor;

        if (Also?.IsKept(fight, knowledge) is false)
            return false;

        if (!actor.IsAlive || actor.Cell is Combatant.NoCell)
            return true;

        if (EachActionOnce && fight.History.Round == fight.Round && fight.History.ThisTurn.Values.Any(count => count > 1))
            return false;

        if (LeavesNoneHurt && Enemies(fight).Any(enemy => enemy.Life < enemy.MaxLife))
            return false;

        if (!KilledOn.IsEmpty && !TurnKillsKept(fight, actor))
            return false;

        var used = Used(fight, knowledge, actor.MovementPoints);
        var moved = Movement switch
        {
            TurnMovement.Still => used <= 0 && (StartCell is not { } start || actor.Cell == start),
            TurnMovement.OnePoint => used == 1,
            TurnMovement.AllPoints => actor.MovementPoints <= 0,
            _ => true,
        };

        // Measured (D639): a fight won in the midst of a turn asks for its movement points still, not for where it ends.
        return moved && (IsWon(fight) || Ends(fight, actor));
    }

    private bool TurnKillsKept(ImaginedFight fight, Combatant actor)
    {
        return TurnKills switch
        {
            TurnKills.Two => KilledOn.Length is 2,
            TurnKills.All => !Enemies(fight).Any(enemy => !enemy.IsSummon),
            TurnKills.EndsOnOne => KilledOn.Contains(actor.Cell) || IsWon(fight),
            _ => true,
        };
    }

    private bool Ends(ImaginedFight fight, Combatant actor)
    {
        return End switch
        {
            TurnEnd.BesideAnAlly => Others(fight, actor, ally: true).Any(cell => MapGeometry.Distance(actor.Cell, cell) is 1),
            TurnEnd.AwayFromAllies => !Others(fight, actor, ally: true).Any(cell => MapGeometry.Distance(actor.Cell, cell) is 1),
            TurnEnd.AwayFromEnemies => !Others(fight, actor, ally: false).Any(cell => MapGeometry.Distance(actor.Cell, cell) is 1),
            TurnEnd.BesideAnEnemy => Others(fight, actor, ally: false).Any(cell => MapGeometry.Distance(actor.Cell, cell) is 1),
            TurnEnd.BesideAnObstacle => BesideAnObstacle(fight.Map, actor.Cell),
            TurnEnd.InLineWithAnAlly => Others(fight, actor, ally: true).Any(cell => InLine(actor.Cell, cell)),
            TurnEnd.InDiagonalWithAnAlly => Others(fight, actor, ally: true).Any(cell => InDiagonal(actor.Cell, cell)),
            TurnEnd.InSightOfAnEnemy => InSight(fight, actor),
            TurnEnd.OutOfEnemiesSight => !InSight(fight, actor),
            _ => true,
        };
    }
}
