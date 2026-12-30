using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Data.Achievements;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Fighting;

/// <summary>The monsters the character's achievements still ask to beat with a challenge won, as the server counts them (D644).</summary>
/// <remarks>
/// The server is asked a category at a time, as the client's achievements window does, and again after a fight won against a
/// monster the category still asked for: what a fight met is its word alone. An objective is met when its value is left out or
/// reaches its target; a finished achievement counts none, its own objectives reading as unmet at times.
/// </remarks>
internal sealed class AchievementHunt
{
    private readonly AchievementCatalog _achievements;
    private readonly IReadOnlyList<int> _chosen;
    private readonly int _mostLevel;
    private readonly Dictionary<int, ImmutableArray<int>> _missing = [];

    /// <summary>Gets the monsters still asked for, by the categories the server answered for.</summary>
    public IReadOnlySet<int> Missing { get; private set; } = new HashSet<int>();

    /// <summary>Initializes a new instance of the <see cref="AchievementHunt"/> class.</summary>
    /// <param name="achievements">The pack's achievements.</param>
    /// <param name="chosen">The achievements to go for; none, all of them.</param>
    /// <param name="mostLevel">The highest level of an achievement to go for.</param>
    public AchievementHunt(AchievementCatalog achievements, IReadOnlyList<int> chosen, int mostLevel)
    {
        _achievements = achievements;
        _chosen = chosen;
        _mostLevel = mostLevel;
    }

    private bool IsSought(CharacterState state, in Achievement achievement)
    {
        return achievement.Level <= _mostLevel && (_chosen.Count is 0 || _chosen.Contains(achievement.Id)) && !state.FinishedAchievements.Contains(achievement.Id);
    }

    private Dictionary<int, Dictionary<int, int>> Sought(CharacterState state)
    {
        // By category, the monster each objective of an achievement sought asks for.
        var sought = new Dictionary<int, Dictionary<int, int>>();

        foreach (var achievement in _achievements.Achievements.Span)
        {
            if (!IsSought(state, achievement))
                continue;

            if (!sought.TryGetValue(achievement.CategoryId, out var objectives))
                sought[achievement.CategoryId] = objectives = [];

            foreach (var objective in _achievements.ObjectivesOf(achievement))
            {
                if (objective.MonsterId > 0)
                    objectives[objective.Id] = objective.MonsterId;
            }
        }

        return sought;
    }

    /// <summary>Asks the server for the categories not known yet.</summary>
    /// <param name="context">The bot's context.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>Whether every category is known; false when the server left one unanswered.</returns>
    public async Task<bool> ReadAsync(BotContext context, CancellationToken cancellationToken)
    {
        var sought = Sought(context.State);

        foreach (var gone in _missing.Keys.Where(category => !sought.ContainsKey(category)).ToList())
            _missing.Remove(gone);

        foreach (var (category, objectives) in sought)
        {
            if (_missing.ContainsKey(category))
                continue;

            // The answer does not name its category: its objectives do.
            var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer
                && message is AchievementCategoryEvent answer
                && answer.Achievements.Any(achievement => achievement.Objectives.Any(objective => objectives.ContainsKey(objective.ObjectiveId))));

            await context.SendAsync(new AchievementCategoryRequest { CategoryId = category }, cancellationToken).ConfigureAwait(false);

            if (await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is not AchievementCategoryEvent progress)
                return false;

            _missing[category] =
            [
                .. progress.Achievements
                    .SelectMany(achievement => achievement.Objectives)
                    .Where(objective => objective.HasValue && objective.Value < objective.Target && objectives.ContainsKey(objective.ObjectiveId))
                    .Select(objective => objectives[objective.ObjectiveId])
                    .Distinct(),
            ];
        }

        Missing = _missing.Values.SelectMany(monsters => monsters).ToHashSet();

        return true;
    }

    /// <summary>Counts the achievements sought that ask for one of some monsters.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="monsters">The monsters.</param>
    /// <returns>How many achievements a win against them brings nearer.</returns>
    public int AskingFor(CharacterState state, IReadOnlySet<int> monsters)
    {
        var count = 0;

        foreach (var achievement in _achievements.Achievements.Span)
        {
            if (!IsSought(state, achievement))
                continue;

            foreach (var objective in _achievements.ObjectivesOf(achievement))
            {
                if (monsters.Contains(objective.MonsterId))
                {
                    count++;

                    break;
                }
            }
        }

        return count;
    }

    /// <summary>Forgets the categories that asked for a monster just beaten, which the server is asked again.</summary>
    /// <param name="beaten">The monsters beaten.</param>
    public void Forget(IReadOnlyCollection<int> beaten)
    {
        foreach (var category in _missing.Where(pair => pair.Value.Any(beaten.Contains)).Select(pair => pair.Key).ToList())
            _missing.Remove(category);
    }
}
