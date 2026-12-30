using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Challenges;
using D3B.Engine.Fights;
using D3B.Engine.Maps;
using D3B.Engine.Tactics;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Fights;

/// <summary>The AI playing the character's fight, one behavior from the placement to the end (D201, D202).</summary>
/// <remarks>
/// <para>
/// The bot sends every request the player would, the client following the server's answers as after its own (D60): the
/// placement's cell, its readiness, then each turn its walks and casts, one at a time, and the turn's end. Once the fight's
/// map is drawn, its display time, it judges the fight's odds, prudent when it would lose (D198), places the character on
/// the cell the AI judges best and says it is ready. Each turn it searches the best sequence (<see cref="FightTactics.Plan"/>),
/// sends its first action, waits for the server's answer and the client's showing it, and searches again from what the
/// server said; it ends its turn at once when nothing is worth doing, instead of waiting for the turn's time. A summon the
/// client controls plays its turns the same, with the same requests, which the server takes as the summon's (9f2).
/// </para>
/// <para>
/// With a profile's challenges (D466), each turn plays for the fight's challenge while it is one the AI keeps: of the
/// character's own turns, its blows or its kills (<see cref="TurnChallenge"/>, D497): the search keeps it while what it costs the turn stays within what
/// its bonus pays, more of it as the fight nears its end; one a plan left is weighed again before the turn ends and at each turn,
/// until the server says it lost. A fight judged too risky plays for them at their plain price, and for none once the character is low (D639).
/// </para>
/// <para>
/// A cast the server refuses with an error text is not weighed again this turn, on that cell, and the next turn weighs it anew:
/// what it refuses depends on what it sees, such as a monster it cannot see. A cast it does not answer within its delay is not
/// cast again this turn, and not this fight once it went unanswered on two turns, for a spell it never answers is one the
/// character cannot cast, and one answer may be lost (D510); a walk not answered ends the turn.
/// The client acknowledges the sequences and says it is ready for each turn by itself (client.md).
/// </para>
/// <para>
/// A character whose profile fights as a mule (D579) is placed as far from the threat as the cells allow, weighing no reach of
/// its own, its challenges' bonus chosen and its readiness said as any other's; each of its turns it ends at once, at the
/// fight's pace, acting nothing. The AI of the host's other bots counts it as no fighting ally (<see cref="WeightsOf"/>).
/// </para>
/// </remarks>
public static class FightPlay
{
    private const int MostActionsATurn = 30;
    private const int MostRefusedATurn = 2;

    // F2 (D510): the turns a spell goes unanswered before it is left out of the fight, the first maybe an answer lost.
    private const int UnansweredTurns = 2;

    // How little of a good turn's damage the enemies may have left after this one for the soul capture to be cast (D682): on 517
    // fights won of the owner's captures, 487 had the state as they ended, 458 with D668's rule; 91 of the 115 of three turns or
    // more, instead of 60.
    private const double SoulsLeft = 0.3;

    // Turns the last blow waits for the soul capture in one fight, and the least share of its life the character waits at (D712):
    // the spell comes back every 3 rounds, its state lasts the round it is cast in and the next.
    private const int MostHeldTurns = 3;
    private const double LeastLifeHolding = 0.5;
    private const int SoulRounds = 2;

    private static readonly FrozenSet<int> _soulSpells = new[] { SoulCapture.SpellId }.ToFrozenSet();

    private static readonly TimeSpan _placementWait = TimeSpan.FromSeconds(45);

    // How long the AI waits for its placement's answer: the server's within 30 ms, measured (D450).
    private static readonly TimeSpan _placedWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _turnWait = TimeSpan.FromMinutes(5);

    // The turns of the character's in a row that took no life from the enemies, and the share of its life, in percent, past
    // which an achievement is kept only while it costs nothing (D633). Not measured.
    private const int MostStillTurns = 3;
    private const int LeastLifeHeld = 40;

    // What an enemy's summon is worth to an AI told to leave them (D634): struck once nothing else is in reach.
    private const double IgnoredSummons = 0.1;

    /// <summary>Plays the character's fight to its end.</summary>
    /// <param name="context">The behavior's context, in a fight.</param>
    /// <param name="tactics">The fight's AI.</param>
    /// <param name="searches">The threads its searches run on, off the thread pool (D508).</param>
    /// <param name="tables">The pack's game tables.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How the fight ended for the character, once the server said; null when it ended unsaid.</returns>
    public static async Task<FightEnd?> PlayAsync(BotContext context, FightTactics tactics, FightSearches searches, GameTables tables, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tactics);
        ArgumentNullException.ThrowIfNull(searches);
        ArgumentNullException.ThrowIfNull(tables);

        var self = context.State.Key.CharacterId;
        var mule = context.Actor.Activity is { IsOver: false, Activity: { FightsItsFights: true, FightsAsMule: true } };
        var weights = mule ? TacticWeights.Mule : TacticWeights.Default;
        var judged = false;
        var risky = false;
        var unanswered = new Dictionary<int, int>();
        var challenged = new HashSet<int>();
        var taming = new Taming();
        var enemiesLife = long.MaxValue;
        var still = 0;
        FightMap? map = null;

        // Not placed until this fight's placement places it, whatever the last fight left (D477).
        context.Actor.Team?.Placed(false);

        // The client draws the fight's map first, as it does a map out of fights (D77); a fight over meanwhile ends the wait.
        await context.WaitUntilAsync(Over, context.Delays.Display, cancellationToken).ConfigureAwait(false);

        try
        {
            while (true)
            {
                var state = context.State;

                if (state.Fight is not { Phase: not FightPhase.Ended } fight)
                    return Ended(context, state.Fight, challenged);

                foreach (var challenge in fight.Challenges.Where(challenge => challenged.Add(challenge.Id)))
                    FightLog.Challenged(context.Log, self, challenge.Id, challenge.Bonus, challenge.Targets.Length);

                if (state.MapId is not { } mapId || !context.Maps.TryGet(mapId, out var data))
                    return null;

                map = map?.Id == mapId ? map : FightMap.Of(data);

                if (!judged && ImaginedFights.Of(state, map, tables, tactics.Blows, null, context.Actor.ConductOf().ExcludedSpells) is { } start)
                {
                    // The owner's choice (D579): a mule stands as far from the threat as it can, and the others' AI fights as
                    // without it, its blows left out of the odds too, which would judge safe a fight it does not fight.
                    Func<long, bool> mules = ally => context.Actor.Team?.FightsAsMule(ally) == true;
                    var judging = start.Fight.Without(mules);
                    var odds = await searches.RunAsync(() => tactics.Odds(judging, start.Knowledge), cancellationToken).ConfigureAwait(false);

                    weights = mule ? TacticWeights.Mule : WeightsOf(state.Fight ?? fight, self, odds.IsRisky, mules);
                    risky = odds.IsRisky;
                    judged = true;
                    FightLog.Judged(context.Log, self, odds.TurnsToWin, odds.TurnsToLose, odds.IsRisky);
                }

                if (fight.Phase is FightPhase.Placement)
                {
                    // Measured live: the fight's context comes before the server shows the character and its team's cells.
                    if (!Shown(fight, self))
                    {
                        await context.WaitUntilAsync(next => next.Fight is not { Phase: FightPhase.Placement } placing || Shown(placing, self), context.Delays.Placed, cancellationToken).ConfigureAwait(false);

                        continue;
                    }

                    // Placed once a fight when its readiness is the game's (D477), as it says nothing the server answers.
                    if (!fight.IsReady && context.Actor.Team?.IsPlaced != true)
                        await PlaceAsync(context, tactics, searches, tables, map, weights, cancellationToken).ConfigureAwait(false);

                    await context.WaitUntilAsync(next => next.Fight is not { Phase: FightPhase.Placement }, _placementWait, cancellationToken).ConfigureAwait(false);

                    continue;
                }

                if (!fight.IsOwnTurn)
                {
                    await context.WaitUntilAsync(next => next.Fight is not { Phase: FightPhase.Fighting, IsOwnTurn: false }, _turnWait, cancellationToken).ConfigureAwait(false);

                    continue;
                }

                if (mule)
                {
                    await EndTurnAsync(context, fight.PlayingId ?? self, 0, cancellationToken).ConfigureAwait(false);
                    await context.WaitUntilAsync(next => next.Fight is not { IsOwnTurn: true }, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

                    continue;
                }

                // What holds an achievement at any price must not hold the fight for ever, nor lose it (D633).
                if (fight.PlayingId == self)
                {
                    var life = fight.Fighters.Values.Where(fighter => fighter.IsAlive && fighter.Team != fight.Team).Sum(fighter => (long)fighter.Life);

                    if (enemiesLife is not long.MaxValue)
                        taming.MostTaken = Math.Max(taming.MostTaken, enemiesLife - life);

                    still = life < enemiesLife ? 0 : still + 1;
                    enemiesLife = life;
                }

                var pressed = still >= MostStillTurns || fight.Fighters.GetValueOrDefault(self) is { MaxLife: > 0 } own && own.Life * 100L < LeastLifeHeld * own.MaxLife;

                // The pack's challenges are read only once a turn may play for one.
                var playing = context.Actor.Activity is { IsOver: false, Activity: { FightsItsFights: true } running } ? running : null;
                ImmutableArray<(int Id, TurnChallenge Challenge)> playedFor = playing is null || fight.Challenges.IsEmpty
                    ? []
                    : ChallengesOf(fight, tables.Challenges, playing.Challenges, risky, fight.PlayingId ?? self, playing.PlaysAchievement, pressed, playing.ChosenChallenges);

                await PlayTurnAsync(context, tactics, searches, tables, map, playing?.IgnoresSummons is true ? weights with { EnemySummons = IgnoredSummons } : weights, unanswered, playedFor, taming, cancellationToken).ConfigureAwait(false);
                await context.WaitUntilAsync(next => next.Fight is not { IsOwnTurn: true }, context.Delays.Answer, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            context.Actor.Team?.FightOver();
        }
    }

    /// <summary>Gets the weights the AI plays a fight with: prudent when it would lose, a little bolder beside allies of its group (D454).</summary>
    /// <param name="fight">The fight, as the bot knows it.</param>
    /// <param name="self">The character.</param>
    /// <param name="risky">Whether the AI judged the fight too risky.</param>
    /// <param name="mule">Tells whether an allied character fights as a mule, which passes its turns and is no fighting ally (D579); none, when not given.</param>
    /// <returns>The weights.</returns>
    internal static TacticWeights WeightsOf(FightState fight, long self, bool risky, Func<long, bool>? mule = null)
    {
        if (risky)
            return TacticWeights.Prudent;

        var allies = fight.Fighters.Values.Any(fighter => fighter.Id != self && fighter.Team == fight.Team && fighter.IsAlive && fighter.BreedId is not null && fighter.SummonerId is null
            && mule?.Invoke(fighter.Id) != true);

        return allies ? TacticWeights.Group : TacticWeights.Default;
    }

    /// <summary>Gets the challenges the AI plays for in a turn, not yet won nor lost: a boss's achievements first, then those whose bonus is the highest (D466, D497, D633).</summary>
    /// <param name="fight">The fight, as the bot knows it.</param>
    /// <param name="catalog">The client's challenges, whose completion criteria say what each asks.</param>
    /// <param name="play">Which challenges the profile plays for.</param>
    /// <param name="risky">Whether the AI judged the fight too risky: then no price is raised, and none is played for once pressed, the fight's safety first.</param>
    /// <param name="fighterId">The fighter whose turn it is, the character or a summon it controls.</param>
    /// <param name="achievements">Tells whether the profile plays for an achievement, by its challenge; for none, when not given.</param>
    /// <param name="pressed">Whether the achievements and the challenges listed no longer hold at any price, nor any price is raised: the fight stands still, or the character is low.</param>
    /// <param name="chosen">The challenges the profile lists, which <see cref="ChallengePlay.Chosen"/> plays for alone, at any price; none, when not given.</param>
    /// <returns>The challenges and what each asks of the turn.</returns>
    internal static ImmutableArray<(int Id, TurnChallenge Challenge)> ChallengesOf(FightState fight, ChallengeCatalog catalog, ChallengePlay play, bool risky, long fighterId, Func<int, bool>? achievements = null, bool pressed = false, IReadOnlyList<int>? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(catalog);

        var played = new List<(int Id, TurnChallenge Challenge, bool IsAchievement)>();
        var enemies = fight.Fighters.Values.Where(fighter => fighter.Team != fight.Team && fighter.SummonerId is null).ToList();
        var whole = enemies.Sum(enemy => (long)enemy.MaxLife);

        // What presses the achievements holds the prices down too: a challenge never makes a fight stand still.
        var fightLeft = risky || pressed || whole <= 0 ? 1 : enemies.Where(enemy => enemy.IsAlive).Sum(enemy => (double)enemy.Life) / whole;

        foreach (var challenge in fight.Challenges)
        {
            if (challenge.Succeeded is not null || FightChallenges.TurnOf(fight, challenge, catalog, fighterId) is not { } turn)
                continue;

            // An achievement is won once for all and gives no bonus to weigh: the profile that asks for it pays its turns.
            if (catalog.TryGetChallenge(challenge.Id, out var known) && known.IsAchievement)
            {
                if (achievements?.Invoke(challenge.Id) is true)
                    played.Add((challenge.Id, risky || pressed ? turn : turn.KeptThisTurn(), true));
            }
            else if (!(risky && pressed) && (play is ChallengePlay.Chosen ? FightChallenges.IsChosen(catalog, challenge.Id, chosen ?? []) : (int)turn.Difficulty < (int)play))
            {
                // The owner's choice (D640): one the profile lists is held at any price, as an achievement, until the character is pressed.
                played.Add((challenge.Id, play is ChallengePlay.Chosen && !pressed ? turn.KeptThisTurn() : turn.Nearing(fightLeft), false));
            }
        }

        return [.. played.OrderByDescending(challenge => challenge.IsAchievement).ThenByDescending(challenge => challenge.Challenge.Bonus).Select(challenge => (challenge.Id, challenge.Challenge))];
    }

    /// <summary>Searches a turn's plan that keeps as many of its challenges as their prices allow (D633).</summary>
    /// <param name="search">Searches the best plan that keeps a challenge, or the best of all when it costs too much.</param>
    /// <param name="challenges">The challenges, the dearest to the profile first.</param>
    /// <returns>The plan, and the challenges it keeps.</returns>
    /// <remarks>All are tried at once, which most turns keep; else one after the other, each kept with those before it or left.</remarks>
    internal static async Task<(TurnPlan Plan, ImmutableArray<(int Id, TurnChallenge Challenge)> Kept)> PlanAsync(Func<TurnChallenge?, Task<TurnPlan>> search, ImmutableArray<(int Id, TurnChallenge Challenge)> challenges)
    {
        ArgumentNullException.ThrowIfNull(search);

        if (challenges.IsEmpty)
            return (await search(null).ConfigureAwait(false), []);

        var priceless = challenges.Count(challenge => double.IsPositiveInfinity(challenge.Challenge.MostLoss));

        // One with a price beside one without would be kept at any price too: those are weighed one by one.
        if (priceless is 0 || priceless == challenges.Length)
        {
            var all = await search(TurnChallenge.Together([.. challenges.Select(challenge => challenge.Challenge)])).ConfigureAwait(false);

            if (all.KeepsChallenge || challenges.Length is 1)
                return (all, all.KeepsChallenge ? challenges : []);
        }

        TurnPlan? best = null;
        TurnPlan? free = null;
        var kept = ImmutableArray<(int Id, TurnChallenge Challenge)>.Empty;

        foreach (var challenge in challenges)
        {
            var plan = await search(TurnChallenge.Together([.. kept.Select(known => known.Challenge), challenge.Challenge])).ConfigureAwait(false);

            if (!plan.KeepsChallenge)
            {
                free = plan;

                continue;
            }

            if (best is not null && !double.IsPositiveInfinity(challenge.Challenge.MostLoss) && best.Score - plan.Score > challenge.Challenge.MostLoss * Math.Max(challenge.Challenge.TurnGain, best.Score - best.Standing))
                continue;

            best = plan;
            kept = kept.Add(challenge);
        }

        return (best ?? free!, kept);
    }

    /// <summary>Gets the challenge a turn plays for as the server last told of it, before each plan of the turn (D497).</summary>
    /// <param name="played">The challenge and what it asked of the turn so far.</param>
    /// <param name="fight">The fight, as the bot knows it now.</param>
    /// <param name="catalog">The client's challenges.</param>
    /// <param name="fighterId">The fighter whose turn it is.</param>
    /// <returns>The challenge with what the turn's casts bound it to, its price and the turn's start kept; null once the server decided it.</returns>
    /// <remarks>The review's finding: a challenge the server said lost during the turn is no longer kept at any price.</remarks>
    internal static (int Id, TurnChallenge Challenge)? Refreshed((int Id, TurnChallenge Challenge) played, FightState? fight, ChallengeCatalog catalog, long fighterId)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (fight?.Challenges.FirstOrDefault(known => known.Id == played.Id) is not { } known)
            return played;

        if (known.Succeeded is not null)
            return null;

        return FightChallenges.TurnOf(fight, known, catalog, fighterId) is { } fresh
            ? (played.Id, fresh with { MostLoss = played.Challenge.MostLoss, FightLeft = played.Challenge.FightLeft, TurnGain = played.Challenge.TurnGain, StartCell = played.Challenge.StartCell })
            : played;
    }

    /// <summary>Gets whether the fighter playing tames the wild mounts: the main alone, on its own turns (D533).</summary>
    /// <param name="role">The character's role in its group's fight.</param>
    /// <param name="playing">The fighter whose turn it is.</param>
    /// <param name="character">The character.</param>
    /// <returns>Whether it tames: never a follower, which keeps its nets, nor a summon, which has none.</returns>
    internal static bool Tames(FightRole role, long playing, long character)
    {
        return role is not FightRole.Follows && playing == character;
    }

    private static FightEnd? Ended(BotContext context, FightState? fight, HashSet<int> challenged)
    {
        var self = context.State.Key.CharacterId;

        // Measured (D461): the server gives each challenge's result before the fight's end, so the ended fight holds them. A
        // challenge listed during a turn the fight ended in never reached the loop's top, where a challenge is said, and is said here, before its result.
        foreach (var challenge in fight?.Challenges ?? [])
        {
            if (challenged.Add(challenge.Id))
                FightLog.Challenged(context.Log, self, challenge.Id, challenge.Bonus, challenge.Targets.Length);

            FightLog.ChallengeEnded(context.Log, self, challenge.Id, challenge.Succeeded switch { true => "won", false => "lost", null => "with no result" });
        }

        return fight?.End;
    }

    private static bool Placing(FightState fight)
    {
        return fight is { Phase: FightPhase.Placement, IsReady: false };
    }

    private static bool Playing(FightState fight)
    {
        return fight is { Phase: FightPhase.Fighting, IsOwnTurn: true };
    }

    private static bool Shown(FightState fight, long self)
    {
        return fight.Fighters.TryGetValue(self, out var own) && own.Cell is not null && !fight.OwnCells.IsEmpty;
    }

    private static bool Over(CharacterState state)
    {
        return state.Fight is not { Phase: not FightPhase.Ended };
    }

    private static bool StillPlacing(BotContext context)
    {
        return context.State.Fight is { Phase: not FightPhase.Ended } fight && Placing(fight);
    }

    private static (FightOption Option, bool On)[] OptionsOf(FightRole role, FightConduct conduct)
    {
        // The owner's ask (D203, D216): the AI's fight is closed to other players, then to spectators, unless the host lets them
        // in (D590). A master's is left to its party, which the server locks it to (D431, D435), and opened when the server kept
        // it closed from the last (D471); a follower's options are its master's.
        var noSpectators = !conduct.AllowsSpectators;

        return role switch
        {
            FightRole.Leads => [(FightOption.Closed, false), (FightOption.NoSpectators, noSpectators)],
            FightRole.Follows => [],
            _ => [(FightOption.Closed, true), (FightOption.NoSpectators, noSpectators)],
        };
    }

    private static async Task<bool> PacedAsync(BotContext context, Func<FightState, bool> still, CancellationToken cancellationToken)
    {
        // The player's pace, so that the player sees each action (D202). Measured live (D203): a fight may end meanwhile, the
        // last enemy killed, and a request sent after its end left the bot waiting there, its player's next walk out of the
        // fight taken for the player's hand: the pace ends with the fight, and what it held is sent only while the fight asks it.
        await context.WaitUntilAsync(state => state.Fight is not { Phase: not FightPhase.Ended } fight || !still(fight), context.Delays.FightAction, cancellationToken).ConfigureAwait(false);

        return context.State.Fight is { Phase: not FightPhase.Ended } fight && still(fight);
    }

    private static async Task PlaceAsync(BotContext context, FightTactics tactics, FightSearches searches, GameTables tables, FightMap map, TacticWeights weights, CancellationToken cancellationToken)
    {
        var self = context.State.Key.CharacterId;

        if (ImaginedFights.Of(context.State, map, tables, tactics.Blows, null, context.Actor.ConductOf().ExcludedSpells) is not { } imagined || context.State.Fight is not { } fight)
            return;

        var role = context.Actor.Team?.Role ?? FightRole.Alone;
        var conduct = context.Actor.ConductOf();

        // Measured on the owner's game of 2026-11-20 (D471): a toggle, each; the server keeps a team's options from one fight of
        // its leader to the next, showing them as the placement starts, so that only those not yet as wanted are toggled.
        foreach (var (option, on) in OptionsOf(role, conduct))
        {
            // Read again after the pace: a toggle flips the option, and the server shows the options after the placement's cells,
            // measured, so that one not yet shown may come meanwhile.
            if (context.State.Fight?.Options.TryGetValue(option, out var shown) == true && shown == on)
                continue;

            if (!await PacedAsync(context, Placing, cancellationToken).ConfigureAwait(false) || context.State.Fight?.Options.GetValueOrDefault(option) == on)
                continue;

            var set = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is FightOptionUpdateEvent update && update.Option == option && update.Enabled == on);

            await context.SendAsync(new FightOptionToggleRequest { Option = option }, cancellationToken).ConfigureAwait(false);
            await set.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);
        }

        await ChooseBonusAsync(context, cancellationToken).ConfigureAwait(false);

        var order = (context.State.Fight ?? fight).TurnOrder;
        var rule = RuleOf(context.Actor, conduct);
        var cell = await CellAsync(imagined.Fight, imagined.Knowledge).ConfigureAwait(false);

        if (!await PacedAsync(context, Placing, cancellationToken).ConfigureAwait(false))
            return;

        if (cell != imagined.Fight.Actor.Cell)
        {
            var moved = context.Expect((side, _, state) => side is RelayDirection.FromServer && state.Fight?.Fighters.GetValueOrDefault(self)?.Cell == cell);

            await context.SendAsync(new FightPlacementPositionRequest { CellId = cell, FighterId = self }, cancellationToken).ConfigureAwait(false);
            // Measured on the owner's test of 2026-11-19 (D450): the server answers a move to a free cell within 30 ms; one to
            // a cell an ally chose at the same time it answers by swapping the two, which the state does not read, and
            // waiting its whole answer delay cost each such follower 3 s before it said it was ready.
            await moved.WaitAsync(_placedWait < context.Delays.Answer ? _placedWait : context.Delays.Answer, cancellationToken).ConfigureAwait(false);
        }

        FightLog.Placed(context.Log, self, context.State.Fight?.Fighters.GetValueOrDefault(self)?.Cell ?? cell);

        // Its companions next, by the same rule: the request names the fighter it places (D699).
        foreach (var companion in context.State.Fight?.Fighters.Values.Where(fighter => fighter.MasterId == self).Select(fighter => fighter.Id).ToArray() ?? [])
            await PlaceCompanionAsync(companion).ConfigureAwait(false);

        // In a group the game follows, the server sets the follower ready as its master is (D477): the owner's ask, a readiness
        // of each follower is needless.
        if (context.Actor.Team is { LeavesReadyToTheGame: true } follower)
        {
            follower.Placed(true);

            return;
        }

        // A master is ready once its followers joining are placed (D434), lest the fight start without them.
        if (role is FightRole.Leads && context.Actor.Team is { } team)
            await team.PlacedAsync(context, _placementWait, cancellationToken).ConfigureAwait(false);

        // The host may leave the pace out here (D590): the server answered the placement before, and the readiness draws nothing.
        if (!(conduct.ReadiesAtOnce ? StillPlacing(context) : await PacedAsync(context, Placing, cancellationToken).ConfigureAwait(false)))
            return;

        var ready = context.Expect((side, _, state) => side is RelayDirection.FromServer && state.Fight is { IsReady: true } or not { Phase: FightPhase.Placement });

        await context.SendAsync(new FightReadyRequest { Ready = true }, cancellationToken).ConfigureAwait(false);
        await ready.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        async Task<int> CellAsync(ImaginedFight placing, FightKnowledge knowledge)
        {
            return rule switch
            {
                PlacementRule.NearestEnemies => FightTactics.PlaceByDistance(placing, fight.OwnCells, nearest: true),
                PlacementRule.FurthestFromEnemies => FightTactics.PlaceByDistance(placing, fight.OwnCells, nearest: false),
                _ => await searches.RunAsync(() => tactics.Place(placing, fight.OwnCells, knowledge, weights, order), cancellationToken).ConfigureAwait(false),
            };
        }

        async Task PlaceCompanionAsync(long id)
        {
            if (ImaginedFights.Of(context.State, map, tables, tactics.Blows, null) is not { } now || now.Fight.Fighters.FirstOrDefault(fighter => fighter.Id == id) is not { } companion)
                return;

            // Its spells not listed yet, there is nothing to judge a cell by: it stays where the server put it.
            if (rule is PlacementRule.Judged && !now.Knowledge.Spells.ContainsKey(id))
                return;

            var wanted = await CellAsync(now.Fight with { ActorId = id }, now.Knowledge).ConfigureAwait(false);

            if (wanted == companion.Cell || !await PacedAsync(context, Placing, cancellationToken).ConfigureAwait(false))
                return;

            var placed = context.Expect((side, _, state) => side is RelayDirection.FromServer && state.Fight?.Fighters.GetValueOrDefault(id)?.Cell == wanted);

            await context.SendAsync(new FightPlacementPositionRequest { CellId = wanted, FighterId = id }, cancellationToken).ConfigureAwait(false);

            if (await placed.WaitAsync(_placedWait < context.Delays.Answer ? _placedWait : context.Delays.Answer, cancellationToken).ConfigureAwait(false) is null)
                FightLog.CompanionNotPlaced(context.Log, self, id, companion.Cell);
            else
                FightLog.CompanionPlaced(context.Log, self, id, wanted);
        }
    }

    // The profile's choice, for a fight its activity has the AI play; else the host's (D699).
    private static PlacementRule RuleOf(BotActor actor, FightConduct conduct)
    {
        return (actor.Activity is { IsOver: false, Activity: { FightsItsFights: true } activity } ? activity.Placement : PlacementChoice.Settings) switch
        {
            PlacementChoice.Judged => PlacementRule.Judged,
            PlacementChoice.NearestEnemies => PlacementRule.NearestEnemies,
            PlacementChoice.FurthestFromEnemies => PlacementRule.FurthestFromEnemies,
            _ => conduct.Placement,
        };
    }

    private static async Task ChooseBonusAsync(BotContext context, CancellationToken cancellationToken)
    {
        // The profile's choice, its step's in a list (D438), only for a fight its activity has the AI play: none out of one, nor
        // with the host's Fights:Alone over a harvest whose AI does not fight, whose hidden choice the player cannot see.
        ChallengeBonus? wanted = context.Actor.Activity is { IsOver: false, Activity: { FightsItsFights: true } activity } ? BonusOf(activity.ChallengeReward) : null;

        if (wanted is not { } bonus)
            return;

        // Measured (D438): the client sends its player's last choice by itself as the placement starts, the server answering
        // at once; sent before it, the bot's would be undone by it.
        await context.WaitUntilAsync(state => state.Fight is not { ChallengeBonus: null } || !Placing(state.Fight), context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        if (context.State.Fight?.ChallengeBonus == bonus || !await PacedAsync(context, Placing, cancellationToken).ConfigureAwait(false))
            return;

        var chosen = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is ChallengeBonusChoiceSelectedEvent selected && selected.Bonus == bonus);

        await context.SendAsync(new ChallengeBonusChoiceRequest { Bonus = bonus }, cancellationToken).ConfigureAwait(false);

        // Measured (D446): the server answers each member of a group, the bonus each character's own; unanswered, the
        // placement goes on.
        var answer = await chosen.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        FightLog.BonusChosen(context.Log, context.State.Key.CharacterId, bonus, answer is null ? "unanswered" : "set");
    }

    private static ChallengeBonus? BonusOf(ChallengeReward reward)
    {
        return reward switch
        {
            ChallengeReward.Drop => ChallengeBonus.Drop,
            ChallengeReward.Experience => ChallengeBonus.Experience,
            _ => null,
        };
    }

    private static async Task PlayTurnAsync(BotContext context, FightTactics tactics, FightSearches searches, GameTables tables, FightMap map, TacticWeights weights, Dictionary<int, int> unanswered, ImmutableArray<(int Id, TurnChallenge Challenge)> challenges, Taming taming, CancellationToken cancellationToken)
    {
        // The character's turn, or a summon's it controls.
        var self = context.State.Fight?.PlayingId ?? context.State.Key.CharacterId;
        var refused = new HashSet<(int SpellId, int Cell)>();
        var leftOut = unanswered.Where(spell => spell.Value >= UnansweredTurns).Select(spell => spell.Key).ToHashSet();
        var refusals = 0;
        var acted = 0;
        var holding = false;
        (int ActionPoints, int MovementPoints)? turnPoints = context.State.Fight?.Fighters.GetValueOrDefault(self) is { } own ? (own.ActionPoints, own.MovementPoints) : null;
        ImmutableArray<int>? turnStates = null;

        var startCell = context.State.Fight?.Fighters.GetValueOrDefault(self)?.Cell;

        challenges = [.. challenges.Select(challenge => (challenge.Id, challenge.Challenge with { StartCell = startCell }))];

        // The challenges the turn's plans left, not lost until the server says so, and what the turn's first plan gained.
        var dropped = ImmutableArray<(int Id, TurnChallenge Challenge)>.Empty;
        double? turnGain = null;

        for (; acted < MostActionsATurn; acted++)
        {
            // What the server answered last is whole once its sequences closed.
            await context.WaitUntilAsync(state => state.Fight is not { Sequences.IsEmpty: false }, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

            if (context.State.Fight is not { IsOwnTurn: true } || ImaginedFights.Of(context.State, map, tables, tactics.Blows, turnPoints, context.Actor.ConductOf().ExcludedSpells) is not { } imagined)
                return;

            if (leftOut.Count > 0)
                imagined = (imagined.Fight, imagined.Knowledge.Without(leftOut));

            // A state the character began its turn with is no gain put back by a later plan of the turn (D503).
            turnStates ??= imagined.Fight.Actor.States;
            imagined = (imagined.Fight, imagined.Knowledge with { TurnStates = turnStates.Value });

            var levels = imagined.Knowledge.SpellsOf(self);

            ImmutableArray<(int Id, TurnChallenge Challenge)> Told(ImmutableArray<(int Id, TurnChallenge Challenge)> known)
            {
                return [.. known.Select(challenge => Refreshed(challenge, context.State.Fight, tables.Challenges, self))
                    .OfType<(int Id, TurnChallenge Challenge)>()
                    .Select(challenge => (challenge.Id, challenge.Challenge.Refusing(levels, tables.Spells)))];
            }

            challenges = Told(challenges);
            dropped = Told(dropped);

            // The owner's choice (D533): the main tames a wild mount first, and spares the mounts while one may still be tamed.
            var tamed = TamingOf(context, tactics, tables, imagined, self, taming);

            if (tamed.Plan.IsPending)
                imagined = (imagined.Fight, imagined.Knowledge with { Spared = tamed.Mounts });

            var first = tamed.Plan;

            var asked = imagined;

            Task<TurnPlan> SearchAsync(TurnChallenge? keeping)
            {
                return searches.RunAsync(() => tactics.Plan(asked.Fight, asked.Knowledge, weights, TurnSearchLimits.Default, refused, keeping), cancellationToken);
            }

            var (plan, kept) = !first.Actions.IsEmpty
                ? (new TurnPlan(first.Actions, 0, 0, 0, TimeSpan.Zero), challenges.RemoveAll(challenge => !KeepsChallenge(first, asked.Fight, challenge.Challenge)))
                : await PlanAsync(SearchAsync, challenges).ConfigureAwait(false);

            if (first.Actions.IsEmpty)
                turnGain ??= Math.Max(0, plan.Score - plan.Standing);

            // The owner's choice (D668): the main casts the soul capture as the fight is about to end, its state lasting two turns.
            var souled = first.Actions.IsEmpty && EndsNext(context.State.Fight, plan, taming) ? SoulOf(context, tactics, tables, imagined, self, taming) : TamingPlan.None;

            // The point the owner insists on (D712): what ends the fight waits for a turn the capture holds, one enemy left alive.
            if (first.Actions.IsEmpty && souled.Actions.IsEmpty && plan.EnemyLifeLeft <= 0 && SparedForSoul(context, tables, imagined, self, taming) is { } spared)
            {
                if (!holding)
                {
                    holding = true;
                    taming.HeldTurns++;
                    FightLog.HoldsForSoul(context.Log, self);
                }

                asked = (imagined.Fight, imagined.Knowledge with { Spared = [.. imagined.Knowledge.Spared, spared] });
                (plan, kept) = await PlanAsync(SearchAsync, challenges).ConfigureAwait(false);
            }

            if (!souled.Actions.IsEmpty)
                (plan, kept) = (new TurnPlan(souled.Actions, 0, 0, 0, plan.Elapsed), challenges.RemoveAll(challenge => !KeepsChallenge(souled, asked.Fight, challenge.Challenge)));

            // Nothing more is worth doing: a challenge left on the way may still be kept by what is left of the turn (D639).
            if (plan.IsEmpty && !dropped.IsEmpty)
                (plan, kept) = await PlanAsync(SearchAsync, [.. kept.Select(challenge => (challenge.Id, challenge.Challenge.KeptThisTurn())), .. dropped]).ConfigureAwait(false);

            if (!tamed.Plan.Actions.IsEmpty)
                FightLog.Taming(context.Log, self, tamed.Plan.Actions[^1].Cell);
            else if (!souled.Actions.IsEmpty)
                FightLog.SoulCapture(context.Log, self);
            else
                FightLog.Planned(context.Log, self, plan.Actions.Length, plan.Score, plan.Standing, plan.Weighed, (long)plan.Elapsed.TotalMilliseconds);

            // One the turn kept so far is kept to its end, whatever is left of it to gain.
            foreach (var (id, challenge) in challenges.Where(challenge => !kept.Any(held => held.Id == challenge.Id)))
            {
                dropped = dropped.Add((id, challenge with { TurnGain = turnGain ?? 0 }));
                FightLog.ChallengeLeft(context.Log, self, id);
            }

            dropped = dropped.RemoveAll(challenge => kept.Any(held => held.Id == challenge.Id));
            challenges = [.. kept.Select(challenge => (challenge.Id, challenge.Challenge.KeptThisTurn()))];

            if (plan.IsEmpty)
                break;

            var action = plan.Actions[0];

            if (!await PacedAsync(context, Playing, cancellationToken).ConfigureAwait(false))
                return;

            if (action.Kind is TacticActionKind.Walk)
            {
                if (!await WalkAsync(context, tactics, imagined.Fight, action.Cell, cancellationToken).ConfigureAwait(false))
                    break;
            }
            else if (await CastAsync(context, self, action, cancellationToken).ConfigureAwait(false) is var answer and not CastAnswer.Cast)
            {
                // Measured live (D203): a spell the server leaves unanswered, such as a transformed character's own, is
                // refused again on every cell: it is not cast again this turn, and not this fight once a second turn left it
                // unanswered, for one answer lost left a key spell out of the whole fight (F2, D510). One it refuses with a
                // text depends on what the server sees (D407): a target invisible for some turns left the spell out of the
                // whole fight, and the AI passed its turns once the monsters were seen again.
                refused.Add((action.SpellId, action.Cell));

                // A taming the server did not take is not tried again this fight: the mounts are no longer spared.
                if (MountCapture.TamingSpells.Contains(action.SpellId))
                    taming.IsOver = true;

                // Nor a soul capture: the global cooldown of a group's other caster, or a stone too weak, would refuse it again.
                if (action.SpellId is SoulCapture.SpellId)
                    taming.SoulsOver = true;

                if (answer is CastAnswer.Unanswered && leftOut.Add(action.SpellId))
                    unanswered[action.SpellId] = unanswered.GetValueOrDefault(action.SpellId) + 1;

                if (++refusals >= MostRefusedATurn)
                    break;
            }
            else if (action.SpellId is SoulCapture.SpellId)
            {
                taming.SoulRound = imagined.Fight.Round;
            }
        }

        await EndTurnAsync(context, self, acted, cancellationToken).ConfigureAwait(false);
    }

    private static async Task EndTurnAsync(BotContext context, long self, int acted, CancellationToken cancellationToken)
    {
        // The owner's ask (D479): the turn's end waits for no pace once the turn acted. A turn with no action keeps it, and so
        // does one that killed the last enemy, whose fight the server may end meanwhile: a request sent after its end left
        // the bot waiting (D203).
        var paced = acted is 0 || context.State.Fight is { } after && !after.Fighters.Values.Any(fighter => fighter.IsAlive && fighter.Team != after.Team);

        if (context.State.Fight is not { Phase: not FightPhase.Ended, IsOwnTurn: true } || (paced && !await PacedAsync(context, Playing, cancellationToken).ConfigureAwait(false)))
            return;

        var ended = context.Expect((side, message, state) => side is RelayDirection.FromServer && (message is FightTurnEndEvent { FighterId: var fighter } && fighter == self || state.Fight is not { IsOwnTurn: true }));

        await context.SendAsync(new FightTurnFinishRequest(), cancellationToken).ConfigureAwait(false);
        await ended.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);
        FightLog.TurnEnded(context.Log, self, acted);
    }

    private static (TamingPlan Plan, ImmutableArray<long> Mounts) TamingOf(BotContext context, FightTactics tactics, GameTables tables, (ImaginedFight Fight, FightKnowledge Knowledge) imagined, long self, Taming taming)
    {
        var races = context.Actor.Activity is { IsOver: false, Activity: { FightsItsFights: true } activity } ? activity.MountRaces : [];

        if (races.Count is 0 || taming.IsOver || !Tames(context.Actor.Team?.Role ?? FightRole.Alone, self, context.State.Key.CharacterId) || context.State.Fight is not { } fight)
            return (TamingPlan.None, []);

        // A species' net tames only its own species (D533): the other mounts are struck as any monster.
        var worn = context.State.Inventory.Values.FirstOrDefault(stack => stack.Position is InventoryItem.FightConsumable)?.ItemId;
        var mounts = MountCapture.Targets(fight, tables.Monsters, MountCapture.RacesFor(worn, races));

        if (mounts.IsEmpty)
            return (TamingPlan.None, []);

        var plan = tactics.Taming(imagined.Fight, imagined.Knowledge, MountCapture.TamingSpells, mounts.ToHashSet());

        if (!plan.IsPending && !taming.Said && !imagined.Knowledge.SpellsOf(self).Any(level => MountCapture.TamingSpells.Contains(level.SpellId)))
        {
            taming.Said = true;
            FightLog.NoCaptureNet(context.Log, self, mounts.Length);
        }

        return (plan, mounts);
    }

    // Whether the turn's plan ends the fight, or leaves so little that the next turn does: the two the capture's state covers.
    private static bool EndsNext(FightState? fight, TurnPlan plan, Taming taming)
    {
        if (fight is null)
            return false;

        var life = fight.Fighters.Values.Where(fighter => fighter.IsAlive && fighter.Team != fight.Team).Sum(fighter => (long)fighter.Life);

        return plan.EnemyLifeLeft <= SoulsLeft * Math.Max(taming.MostTaken, life - plan.EnemyLifeLeft);
    }

    private static bool SeeksSoul(BotContext context, GameTables tables, long self, Taming taming)
    {
        return context.Actor.Activity is { IsOver: false, Activity: { FightsItsFights: true, CapturesSouls: true } }
            && !taming.SoulsOver
            && Tames(context.Actor.Team?.Role ?? FightRole.Alone, self, context.State.Key.CharacterId)
            && context.State.Fight is { } fight
            && SoulCapture.HoldsSoul(fight, tables.Monsters);
    }

    // The enemy the last blow is held from until the capture is cast: the one with the most life left. None when the capture holds, may never be cast, or when the character is too weak to wait.
    private static long? SparedForSoul(BotContext context, GameTables tables, (ImaginedFight Fight, FightKnowledge Knowledge) imagined, long self, Taming taming)
    {
        var fight = imagined.Fight;
        var actor = fight.Actor;
        var worn = context.State.Inventory.Values.Any(stack => stack.Position is InventoryItem.FightConsumable && SoulCapture.Stones.ContainsKey(stack.ItemId));

        if (!worn || !SeeksSoul(context, tables, self, taming) || fight.Round - taming.SoulRound < SoulRounds || actor.Life < LeastLifeHolding * actor.MaxLife
            || !imagined.Knowledge.SpellsOf(self).Any(level => level.SpellId is SoulCapture.SpellId))
        {
            return null;
        }

        // The turn that begins past the last one held kills: the fight does not last for a soul.
        if (taming.HeldTurns >= MostHeldTurns && taming.HeldRound != fight.Round)
            return null;

        taming.HeldRound = fight.Round;

        return fight.Fighters.Where(fighter => fighter.IsAlive && fighter.Team != actor.Team).MaxBy(fighter => fighter.Life)?.Id;
    }

    private static TamingPlan SoulOf(BotContext context, FightTactics tactics, GameTables tables, (ImaginedFight Fight, FightKnowledge Knowledge) imagined, long self, Taming taming)
    {
        if (!SeeksSoul(context, tables, self, taming) || imagined.Fight.Round - taming.SoulRound < SoulRounds)
            return TamingPlan.None;

        // The capture is cast on the caster itself, as a taming on its mount: the same rules, its cell the only target. With no
        // stone worn, the state it needs is missing and the rules refuse it.
        return tactics.Taming(imagined.Fight, imagined.Knowledge, _soulSpells, new HashSet<long> { self });
    }

    private static bool KeepsChallenge(TamingPlan taming, ImaginedFight fight, TurnChallenge challenge)
    {
        // A lone cast the challenge allows keeps it; a walk is not weighed against it, so the challenge is left rather than
        // taken for kept and paid for the rest of the turn.
        return taming.Actions is [{ Kind: TacticActionKind.Cast } cast] && challenge.AllowsCast(fight, cast.SpellId);
    }

    private static async Task<bool> WalkAsync(BotContext context, FightTactics tactics, ImaginedFight fight, int cell, CancellationToken cancellationToken)
    {
        var self = fight.ActorId;
        var path = tactics.PathTo(fight, cell);

        if (path.Length < 2 || context.State.MapId is not { } mapId)
            return false;

        var shown = Shown(context, self, SequenceType.Move);
        var walked = context.Expect((side, message, _) => side is RelayDirection.FromServer && (message is MapMovementEvent { ActorId: var actor } && actor == self || message is MapMovementRefusedEvent));

        await context.SendAsync(MapWalk.Request(mapId, new CellPath(path)), cancellationToken).ConfigureAwait(false);

        var answer = await walked.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        FightLog.Walked(context.Log, self, cell, path.Length - 1, answer?.Descriptor.Name ?? "unanswered");

        if (answer is not MapMovementEvent)
            return false;

        // The client shows a step as out of fights, then acknowledges the walk's sequence.
        if (await shown.WaitAsync(context.Delays.Confirmation(path.Length - 1), cancellationToken).ConfigureAwait(false) is null)
            FightLog.NotShown(context.Log, self, TacticActionKind.Walk);

        return true;
    }

    private static async Task<CastAnswer> CastAsync(BotContext context, long self, TacticAction action, CancellationToken cancellationToken)
    {
        // Measured (D218): the server frames a weapon's blow in a sequence of its own, which the client acknowledges as a spell's.
        var shown = Shown(context, self, action.SpellId is WeaponBlows.SpellId ? SequenceType.Weapon : SequenceType.Spell);
        // Measured live (D203): the server refuses a cast with an error text, 29 ms after the request, and nothing else.
        var cast = context.Expect((side, message, _) => side is RelayDirection.FromServer
            && (message is GameActionFightEvent { ActionCase: GameActionFightEvent.ActionOneofCase.Cast, SourceId: var source } && source == self
                || message is TextInformationEvent { Type: TextInformationType.Error }));

        await context.SendAsync(new GameActionFightCastRequest { SpellId = action.SpellId, CellId = action.Cell }, cancellationToken).ConfigureAwait(false);

        var answer = await cast.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        if (answer is TextInformationEvent refusal)
        {
            FightLog.Refused(context.Log, self, action.SpellId, action.Cell, refusal.TextId);

            return CastAnswer.Refused;
        }

        FightLog.Cast(context.Log, self, action.SpellId, action.Cell, answer is null ? "unanswered" : "cast");

        if (answer is null)
            return CastAnswer.Unanswered;

        if (await shown.WaitAsync(context.Delays.Answer + context.Delays.Display, cancellationToken).ConfigureAwait(false) is null)
            FightLog.NotShown(context.Log, self, TacticActionKind.Cast);

        return CastAnswer.Cast;
    }

    private static GameExpectation Shown(BotContext context, long self, SequenceType type)
    {
        // The client acknowledges a sequence of the character's once it showed it, naming the action its end gave.
        int? ended = null;

        return context.Expect((side, message, state) =>
        {
            if (side is RelayDirection.FromServer && message is SequenceEndEvent end && end.AuthorId == self && end.Type == type && ended is null)
                ended = end.ActionId;

            // A fight that ended needs nothing more shown.
            return (side is RelayDirection.FromClient && message is GameActionAcknowledgementRequest acknowledged && ended is { } id && acknowledged.ActionId == id)
                || state.Fight is not { Phase: not FightPhase.Ended };
        });
    }

    private sealed class Taming
    {
        // Whether a taming the server did not take ended the fight's capture.
        public bool IsOver { get; set; }

        // Whether the journal said the character wears no capture net, once a fight.
        public bool Said { get; set; }

        // The most life the enemies lost from one of the character's turns to the next (D668).
        public long MostTaken { get; set; }

        // Whether a soul capture the server did not take ended the fight's.
        public bool SoulsOver { get; set; }

        // The round the soul capture was last cast in, far behind before any (D712).
        public int SoulRound { get; set; } = -100;

        // The turns the last blow was held in, and the round of the last.
        public int HeldTurns { get; set; }

        public int HeldRound { get; set; } = -100;
    }
}
