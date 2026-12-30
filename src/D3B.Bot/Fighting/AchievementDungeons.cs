using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Dungeons;
using D3B.Bot.Fights;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Dungeons;
using D3B.Data.World;
using D3B.Protocol.Game;

namespace D3B.Bot.Fighting;

/// <summary>Runs the dungeons that hold the monsters the achievements still ask for and no other place does, the one nearest to the most achievements first (D713).</summary>
internal sealed class AchievementDungeons
{
    private readonly FightSettings _settings;
    private readonly GameTables _tables;
    private readonly WorldAtlas _atlas;
    private readonly BankingPreferences _banking;
    private readonly Action<GameText> _note;
    private readonly HashSet<int> _left = [];
    private DungeonActivity? _delve;
    private int _delved;

    /// <summary>Gets the dungeon's run under way; null for none.</summary>
    public DungeonActivity? Delve => Volatile.Read(ref _delve);

    /// <summary>Gets the name of the dungeon run.</summary>
    public GameTextValue Name => GameTextValue.Named(_tables.Dungeons.TryGetDungeon(_delved, out var dungeon) ? dungeon.NameId : 0);

    /// <summary>Initializes a new instance of the <see cref="AchievementDungeons"/> class.</summary>
    /// <param name="settings">The hunt's settings, which the dungeons' fights are played by.</param>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="atlas">The world's sub-areas.</param>
    /// <param name="banking">The host's banking.</param>
    /// <param name="note">Says why a dungeon is left.</param>
    public AchievementDungeons(FightSettings settings, GameTables tables, WorldAtlas atlas, BankingPreferences banking, Action<GameText> note)
    {
        _settings = settings;
        _tables = tables;
        _atlas = atlas;
        _banking = banking;
        _note = note;
    }

    /// <summary>Goes on with the run under way, or begins the next: false once no dungeon is left for the monsters missing.</summary>
    /// <param name="context">The bot's context.</param>
    /// <param name="hunt">The achievements.</param>
    /// <param name="challenges">The challenges the fights are played for.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>Whether a run goes on.</returns>
    public async Task<bool> StepAsync(BotContext context, AchievementHunt hunt, ChallengePlay challenges, CancellationToken cancellationToken)
    {
        if (_delve is null && !Begin(context, hunt, challenges))
            return false;

        try
        {
            if (await _delve!.StepAsync(context, cancellationToken).ConfigureAwait(false))
                return true;

            // Gone through once: what the server says it met is read again, and a monster whose challenge was missed is not run
            // after for ever.
            End(hunt);
        }
        catch (ActivityException exception)
        {
            End(hunt);
            _note(exception.Reason ?? GameText.Of(FightTexts.Text("NoteDungeonLeft"), Name));
        }

        return true;
    }

    /// <summary>Answers a fight of the run: one lost leaves the dungeon.</summary>
    /// <param name="ending">How it ended.</param>
    /// <param name="response">What the run was to answer.</param>
    /// <param name="hunt">The achievements.</param>
    public void OnFightOver(FightEnd? ending, InterruptionResponse response, AchievementHunt hunt)
    {
        _delve?.OnFightOver(ending, response);

        if (ending is not { Outcome: FightOutcome.Lost })
            return;

        End(hunt);
        _note(GameText.Of(FightTexts.Text("NoteDungeonLost"), Name));
    }

    /// <summary>Forgets the run under way, whose dungeon is entered again.</summary>
    public void Restart()
    {
        Volatile.Write(ref _delve, null);
        _left.Remove(_delved);
    }

    private void End(AchievementHunt hunt)
    {
        Volatile.Write(ref _delve, null);

        if (_tables.Dungeons.TryGetDungeon(_delved, out var dungeon))
            hunt.Forget(MonstersOf(dungeon));
    }

    private HashSet<int> MonstersOf(Dungeon dungeon)
    {
        var monsters = new HashSet<int>(_tables.Dungeons.BossesOf(dungeon).ToArray());

        foreach (var id in _tables.Dungeons.SubAreasOf(dungeon))
        {
            if (_atlas.TryGetSubArea(id, out var subArea))
                monsters.UnionWith(_atlas.MonstersOf(subArea).ToArray());
        }

        return monsters;
    }

    private bool Begin(BotContext context, AchievementHunt hunt, ChallengePlay challenges)
    {
        var state = context.State;
        var candidates = new List<(Dungeon Dungeon, int Achievements, int Monsters)>();

        foreach (var dungeon in _tables.Dungeons.Dungeons.Span)
        {
            if (_left.Contains(dungeon.Id))
                continue;

            var monsters = MonstersOf(dungeon);

            monsters.IntersectWith(hunt.Missing);

            if (monsters.Count > 0)
                candidates.Add((dungeon, hunt.AskingFor(state, monsters), monsters.Count));
        }

        foreach (var (dungeon, _, _) in candidates.OrderByDescending(candidate => candidate.Achievements).ThenByDescending(candidate => candidate.Monsters).ThenBy(candidate => candidate.Dungeon.OptimalLevel).ThenBy(candidate => candidate.Dungeon.Id))
        {
            _left.Add(dungeon.Id);

            if ((state.Level ?? 1) < dungeon.MinLevel)
            {
                _note(GameText.Of(FightTexts.Text("NoteDungeonLevel"), GameTextValue.Named(dungeon.NameId), GameTextValue.Number(dungeon.MinLevel)));

                continue;
            }

            if (!DungeonActivity.CarriesKey(state, _tables.Dungeons, dungeon))
            {
                _note(GameText.Of(FightTexts.Text("NoteDungeonKey"), GameTextValue.Named(dungeon.NameId)));

                continue;
            }

            _delved = dungeon.Id;
            Volatile.Write(ref _delve, new DungeonActivity(
                new DungeonSettings
                {
                    Dungeons = [dungeon.Id],
                    Runs = 1,
                    LifeShare = _settings.Heal ? Math.Max(_settings.HealBelow, new DungeonSettings().LifeShare) : 1,
                    UseZaaps = _settings.UseZaaps,
                    GoOnFull = true,
                    CaptureSouls = _settings.CaptureSouls,
                    ChallengeReward = _settings.ChallengeReward,
                    Challenges = challenges,
                    ChosenChallenges = _settings.ChosenChallenges,
                    IgnoreSummons = _settings.IgnoreSummons,
                    Placement = _settings.Placement,
                    RestartAfterFailure = false,
                },
                _tables,
                _banking));

            return true;
        }

        return false;
    }
}
