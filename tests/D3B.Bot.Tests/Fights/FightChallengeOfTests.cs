using System.Collections.Immutable;
using D3B.Bot.Fights;
using D3B.Data.Challenges;
using D3B.Engine.Effects;
using D3B.Engine.Tactics;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Fights;

/// <summary>The challenge a turn plays for: those its profile asks for, not yet decided, never in a risky fight once the character is low (D466, D633, D639).</summary>
public sealed class FightChallengeOfTests
{
    private const int Zombie = 1;
    private const int First = 3;
    private const int Barbarian = 9;
    private const int Elemental = 20;
    private const int Focus = 31;
    private const int Prudent = 40;
    private const int Sight = 967;
    private const int Duel = 45;
    private const int BossFirst = 118;
    private const int BossZombie = 757;
    private const int BossStill = 119;
    private const int Boss = 799;
    private const long Self = 7;

    private static readonly int[] _none = [];
    private static readonly string[] _completions = ["TM=1,0", "CK~1", "Ma=1", "SC=hc0,e,s", "SF=1", "TD>1,hc0,e1", "SO=hc0,e1,d", "CK#799,1", "SA=0", "TM=1,0", "CO=e0,m1,tk,n"];
    private static readonly string[] _activations = ["GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0"];

    private static readonly ChallengeCatalog _catalog = new(
        new Challenge[]
        {
            new(Zombie, 742, 1, 1, 1, 0, 0, 0), new(First, 851_058, 3, 1, 3, 0, 0, 0), new(Barbarian, 851_059, 9, 1, 9, 0, 0, 0),
            new(Elemental, 851_060, 20, 1, 20, 0, 0, 0), new(Focus, 851_061, 31, 1, 31, 0, 0, 0),
            new(Prudent, 851_067, 40, 1, 40, 0, 0, 0), new(Duel, 851_071, 45, 1, 45, 0, 0, 0),
            new(BossFirst, 851_072, 118, 3, 118, 0, 0, 0), new(BossStill, 851_073, 119, 3, 119, 0, 0, 0), new(BossZombie, 742, 1, 9, 1, 0, 0, 0), new(Sight, 851_070, 967, 1, 967, 0, 0, 0),
        },
        _none,
        _completions,
        _activations);

    private static FightState Fight(params FightChallenge[] challenges)
    {
        return new FightState { Challenges = [.. challenges] };
    }

    private static FightChallenge Challenge(int id, bool? succeeded = null, params FightChallengeTarget[] targets)
    {
        return new FightChallenge(id, 100, [.. targets], succeeded);
    }

    private static (int Id, TurnChallenge Challenge)? Of(FightState fight, ChallengePlay play = ChallengePlay.Easy, bool risky = false)
    {
        var played = FightPlay.ChallengesOf(fight, _catalog, play, risky, Self);

        return played.IsEmpty ? null : played[0];
    }

    [Fact]
    public void AnEasyChallengeIsPlayedForWithWhatItsCriterionAsks()
    {
        var played = Of(Fight(Challenge(Zombie)));

        Assert.NotNull(played);
        Assert.Equal(Zombie, played.Value.Id);
        Assert.Equal(TurnMovement.OnePoint, played.Value.Challenge.Movement);
        Assert.Equal(0.375, played.Value.Challenge.MostLoss, 6);
    }

    [Fact]
    public void AChallengeThatIsNotEasyIsNotPlayedFor()
    {
        Assert.Null(Of(Fight(Challenge(Barbarian))));
        Assert.Equal(Prudent, Of(Fight(Challenge(Barbarian), Challenge(Prudent)))?.Id);
    }

    [Fact]
    public void ARiskyFightPlaysForItsChallengesAtTheirPlainPriceUntilTheCharacterIsPressed()
    {
        // Half the enemies' life is gone: the price doubles, but in a risky fight or one that presses the character.
        var fight = Fight(Challenge(Zombie)) with
        {
            Fighters = ImmutableSortedDictionary<long, Fighter>.Empty
                .Add(-5, new Fighter { Id = -5, Team = FightTeam.Defender, IsAlive = true, Life = 100, MaxLife = 100 })
                .Add(-6, new Fighter { Id = -6, Team = FightTeam.Defender, IsAlive = false, Life = 100, MaxLife = 100 })
                .Add(-7, new Fighter { Id = -7, Team = FightTeam.Defender, IsAlive = true, Life = 900, MaxLife = 900, SummonerId = -5 }),
        };

        double? Price(bool risky, bool pressed)
        {
            var played = FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.Easy, risky, Self, pressed: pressed);

            return played.IsEmpty ? null : Math.Round(played[0].Challenge.MostLoss, 6);
        }

        Assert.Equal(0.75, Price(risky: false, pressed: false));
        Assert.Equal(0.375, Price(risky: true, pressed: false));
        Assert.Equal(0.375, Price(risky: false, pressed: true));

        // The fight's safety first: a challenge never loses a fight.
        Assert.Null(Price(risky: true, pressed: true));
        Assert.Null(Of(Fight(Challenge(Zombie)), ChallengePlay.None));
    }

    [Fact]
    public void AChallengeDecidedOrUnknownIsNotPlayedFor()
    {
        Assert.Null(Of(Fight(Challenge(Zombie, succeeded: false))));
        Assert.Null(Of(Fight(Challenge(Zombie, succeeded: true))));
        Assert.Null(Of(Fight(Challenge(999))));
    }

    [Fact]
    public void AChallengeOfATargetAimsAtTheFighterTheServerNamed()
    {
        Assert.Equal(-5, Of(Fight(Challenge(First, null, new FightChallengeTarget(-5, []))))?.Challenge.TargetId);
    }

    [Fact]
    public void TueurAVueAimsAtTheTargetTheServerNamedForTheCharacter()
    {
        var sight = Challenge(Sight, null, new FightChallengeTarget(-5, [8]), new FightChallengeTarget(-6, [Self]));

        Assert.Equal(-6, Of(Fight(sight))?.Challenge.TargetId);
    }

    [Fact]
    public void ElementaireHoldsTheFighterToTheElementOfItsFirstBlow()
    {
        var fight = Fight(Challenge(Elemental)) with { FirstElements = ImmutableSortedDictionary<long, int>.Empty.Add(8, 3).Add(Self, 2) };

        Assert.Equal(EffectElement.Fire, Of(fight)?.Challenge.Element);
        Assert.Null(Of(Fight(Challenge(Elemental)))?.Challenge.Element);
    }

    [Fact]
    public void FocusHoldsTheTeamToTheEnemyItStruckWhileItLives()
    {
        var alive = new Fighter { Id = -5, Team = FightTeam.Defender, IsAlive = true };
        var fight = Fight(Challenge(Focus)) with { StruckEnemyId = -5, Fighters = ImmutableSortedDictionary<long, Fighter>.Empty.Add(-5, alive) };

        Assert.Equal(-5, Of(fight)?.Challenge.FocusId);
        Assert.Null(Of(fight with { Fighters = fight.Fighters.SetItem(-5, alive with { IsAlive = false }) })?.Challenge.FocusId);
    }

    [Fact]
    public void BeforeEachPlanTheTurnReadsWhatItsCastsBoundTheChallengeToKeepingItsPrice()
    {
        // The turn's first cast struck in fire: its next plans strike in fire, at the price the turn already paid.
        var played = (Elemental, TurnChallenge.Of("SC=hc0,e,s", 100)!.KeptThisTurn() with { StartCell = 300 });
        var struck = Fight(Challenge(Elemental)) with { FirstElements = ImmutableSortedDictionary<long, int>.Empty.Add(Self, 2) };

        var refreshed = FightPlay.Refreshed(played, struck, _catalog, Self);

        Assert.Equal(EffectElement.Fire, refreshed?.Challenge.Element);
        Assert.Equal(double.PositiveInfinity, refreshed?.Challenge.MostLoss);
        Assert.Equal(300, refreshed?.Challenge.StartCell);
    }

    [Fact]
    public void AChallengeTheServerDecidedDuringTheTurnIsNoLongerPlayedFor()
    {
        var played = (First, TurnChallenge.Of("CK~1", 100)!.KeptThisTurn());

        Assert.Null(FightPlay.Refreshed(played, Fight(Challenge(First, succeeded: false)), _catalog, Self));
        Assert.Equal(played, FightPlay.Refreshed(played, Fight(), _catalog, Self));
    }

    private static int[] Ids(FightState fight, ChallengePlay play, bool risky = false, Func<int, bool>? achievements = null)
    {
        return [.. FightPlay.ChallengesOf(fight, _catalog, play, risky, Self, achievements).Select(challenge => challenge.Id)];
    }

    [Fact]
    public void EachLevelPlaysForItsChallengesAndTheEasierOnes()
    {
        var fight = Fight(Challenge(Zombie), Challenge(Duel), Challenge(Barbarian));

        Assert.Empty(Ids(fight, ChallengePlay.None));
        Assert.Equal([Zombie], Ids(fight, ChallengePlay.Easy));
        Assert.Equal([Zombie, Duel], Ids(fight, ChallengePlay.Medium));
        Assert.Equal([Zombie, Duel, Barbarian], Ids(fight, ChallengePlay.Hard));
    }

    [Fact]
    public void AProfileThatChoosesPlaysForItsListAloneWhateverTheLevelAndADungeonsVersionToo()
    {
        var fight = Fight(Challenge(Zombie), Challenge(Duel), Challenge(Barbarian), Challenge(BossZombie), Challenge(BossFirst));

        int[] Chosen(params int[] chosen)
        {
            return [.. FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.Chosen, false, Self, chosen: chosen).Select(challenge => challenge.Id)];
        }

        Assert.Empty(Chosen());
        Assert.Equal([Barbarian], Chosen(Barbarian));
        Assert.Equal([Zombie, Duel, BossZombie], Chosen(Duel, Zombie));

        // Held at any price (D640), in a risky fight too, until the character is low or the fight stands still.
        double Price(bool risky, bool pressed)
        {
            return FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.Chosen, risky, Self, pressed: pressed, chosen: [Barbarian])[0].Challenge.MostLoss;
        }

        Assert.Equal(double.PositiveInfinity, Price(risky: false, pressed: false));
        Assert.Equal(double.PositiveInfinity, Price(risky: true, pressed: false));
        Assert.Equal(0.375, Price(risky: false, pressed: true), 6);
        Assert.Empty(FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.Chosen, true, Self, pressed: true, chosen: [Zombie]));

        // What a profile offers: the fights' own the AI knows, neither a boss's version nor an achievement.
        Assert.Equal([Zombie, First, Barbarian, Elemental, Focus, Prudent, Duel, Sight], FightChallenges.Choosable(_catalog).Select(challenge => challenge.Id));
        Assert.True(FightChallenges.IsChosen(_catalog, BossFirst, [First]));
    }

    [Fact]
    public void ABosssAchievementsAreAskedForByThemselvesAndComeFirst()
    {
        var fight = Fight(Challenge(Zombie), Challenge(BossFirst) with { Bonus = 0 }) with
        {
            Fighters = ImmutableSortedDictionary<long, Fighter>.Empty.Add(-5, new Fighter { Id = -5, MonsterId = Boss, Team = FightTeam.Defender, IsAlive = true }),
        };

        Assert.Equal([Zombie], Ids(fight, ChallengePlay.Hard));
        Assert.Equal([BossFirst, Zombie], Ids(fight, ChallengePlay.Easy, achievements: _ => true));
        Assert.Equal([BossFirst], Ids(fight, ChallengePlay.None, achievements: _ => true));

        var held = Assert.Single(FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.None, false, Self, _ => true)).Challenge;
        var pressed = Assert.Single(FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.None, false, Self, _ => true, pressed: true)).Challenge;
        var risky = Assert.Single(FightPlay.ChallengesOf(fight, _catalog, ChallengePlay.None, true, Self, _ => true)).Challenge;

        Assert.Equal((-5L, double.PositiveInfinity), (held.TargetId, held.MostLoss));
        Assert.Equal((0, 0), (pressed.MostLoss, risky.MostLoss));
    }

    [Fact]
    public async Task ChallengesThatDoNotGoTogetherAreKeptOneByOne()
    {
        // Three that are worth 100 % each: the first two together are too dear, the third fits with the first.
        ImmutableArray<(int Id, TurnChallenge Challenge)> challenges = [(1, TurnChallenge.Of("TM=1,0", 100)!), (2, TurnChallenge.Of("SAt0", 100)!), (3, TurnChallenge.Of("CK~1", 100)!)];
        var asked = new List<int>();

        Task<TurnPlan> Search(TurnChallenge? challenge)
        {
            var count = 0;
            var versatile = false;

            for (var one = challenge; one is not null; one = one.Also)
            {
                count++;
                versatile |= one.EachActionOnce;
            }

            asked.Add(count);

            return Task.FromResult(new TurnPlan([], 10, 0, 0, TimeSpan.Zero) { KeepsChallenge = !versatile });
        }

        var (plan, kept) = await FightPlay.PlanAsync(Search, challenges);

        Assert.True(plan.KeepsChallenge);
        Assert.Equal([1, 3], kept.Select(challenge => challenge.Id));
        Assert.Equal([3, 1, 2, 2], asked);

        // One alone is searched once, as before.
        asked.Clear();
        Assert.Empty((await FightPlay.PlanAsync(Search, [challenges[1]])).Kept);
        Assert.Equal([1], asked);
    }
}
