using D3B.Data.Challenges;
using D3B.Engine.Effects;
using D3B.Engine.Tactics;

namespace D3B.Bot.Fights;

/// <summary>What a fight's challenge asks of a fighter's turn, with what the server and the fight said of it so far (D466, D497).</summary>
public static class FightChallenges
{
    // Barbare: its criterion, Ma=1, says only that the server judges it, as for every boss's own challenge.
    private const int Barbarian = 9;

    // The client's category of the fights' own challenges, those a boss's version repeats left out.
    private const int FightsOwn = 1;

    /// <summary>Gets the fights' own challenges the AI knows how to keep, which a profile may choose among (D638).</summary>
    /// <param name="catalog">The client's challenges.</param>
    /// <returns>The challenges.</returns>
    public static IReadOnlyList<Challenge> Choosable(ChallengeCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return [.. catalog.Challenges.ToArray().Where(challenge => challenge.CategoryId is FightsOwn && DifficultyOf(catalog, challenge.Id) is not null)];
    }

    /// <summary>Gets how much a challenge asks of the fighter playing.</summary>
    /// <param name="catalog">The client's challenges.</param>
    /// <param name="challengeId">The challenge.</param>
    /// <returns>Its level; null when the AI does not play for it.</returns>
    public static ChallengeDifficulty? DifficultyOf(ChallengeCatalog catalog, int challengeId)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return TurnChallenge.Of(CriterionOf(catalog, challengeId), 0)?.Difficulty;
    }

    /// <summary>Tells whether a fight's challenge is one a profile chose: the same, or a dungeon's version of it, under an id of its own.</summary>
    /// <param name="catalog">The client's challenges.</param>
    /// <param name="challengeId">The fight's challenge.</param>
    /// <param name="chosen">The challenges the profile chose.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsChosen(ChallengeCatalog catalog, int challengeId, IReadOnlyList<int> chosen)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(chosen);

        return chosen.Contains(challengeId) || (AsksOf(catalog, challengeId) is { } asks && chosen.Any(id => AsksOf(catalog, id) == asks));
    }

    private static string? CriterionOf(ChallengeCatalog catalog, int challengeId)
    {
        return challengeId is Barbarian ? TurnChallenge.ByTheWeapon : catalog.CompletionOf(challengeId);
    }

    // Premier and Dernier name the boss in a dungeon, "CK#5684,1", and leave the target to the server elsewhere, "CK~1".
    private static string? AsksOf(ChallengeCatalog catalog, int challengeId)
    {
        return CriterionOf(catalog, challengeId) switch
        {
            { } first when first.StartsWith("CK#", StringComparison.Ordinal) => "CK~1",
            { } last when last.StartsWith("Ck#", StringComparison.Ordinal) => "Ck~1",
            var asks => asks,
        };
    }

    /// <summary>Gets what a challenge asks of a fighter's turn, its target and what the fight bound it to filled in.</summary>
    /// <param name="fight">The fight, as the bot knows it.</param>
    /// <param name="challenge">The challenge.</param>
    /// <param name="catalog">The client's challenges, whose completion criteria say what each asks.</param>
    /// <param name="fighterId">The fighter whose turn it is.</param>
    /// <returns>What it asks; null when it is not one the AI plays for.</returns>
    /// <remarks>
    /// The target is the first the server named whose fighter is alive; for Tueur à vue, the one it named for the fighter, as
    /// it names one an attacker (D461). Élémentaire's element is the one the fighter's first blow struck in, and Focus's enemy
    /// the one its team struck last, while it lives (D497).
    /// </remarks>
    public static TurnChallenge? TurnOf(FightState fight, FightChallenge challenge, ChallengeCatalog catalog, long fighterId)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(challenge);
        ArgumentNullException.ThrowIfNull(catalog);

        if (TurnChallenge.Of(CriterionOf(catalog, challenge.Id), challenge.Bonus) is not { } turn)
            return null;

        var living = challenge.Targets.Where(target => fight.Fighters.GetValueOrDefault(target.FighterId) is not { IsAlive: false }).ToList();
        var target = turn.Strikes is ChallengeStrikes.NearestOnly ? living.Find(target => target.AttackerIds.Contains(fighterId)) : living.FirstOrDefault();

        // What the fight bound the challenge to so far: the element of the fighter's first blow, the enemy its team struck last.
        var element = turn.SameElement && fight.FirstElements.TryGetValue(fighterId, out var first) ? (EffectElement)first : (EffectElement?)null;
        var focus = turn.Strikes is ChallengeStrikes.OneAtATime && fight.StruckEnemyId is { } struck && fight.Fighters.GetValueOrDefault(struck) is { IsAlive: true } ? struck : (long?)null;

        // A boss's achievement names its monster, and the server no target.
        var targetId = turn.TargetMonsterId is { } monster
            ? fight.Fighters.Values.FirstOrDefault(fighter => fighter.MonsterId == monster && fighter.IsAlive && fighter.Team != fight.Team)?.Id
            : target?.FighterId;

        return turn with
        {
            TargetId = targetId,
            Element = element,
            FocusId = focus,
            KillerIds = fight.KillerIds,
            TakenIds = [.. fight.Strikes.Where(strike => strike.AllyId != fighterId).Select(strike => strike.EnemyId)],
            KilledOn = turn.TurnKills is not TurnKills.Free && fight.PlayingId == fighterId ? fight.TurnKills : [],
        };
    }
}
