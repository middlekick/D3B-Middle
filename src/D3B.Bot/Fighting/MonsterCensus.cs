using D3B.Bot.Characters;

namespace D3B.Bot.Fighting;

/// <summary>The monsters an activity met in each sub-area, which tells those the game lists there and that never are (D650).</summary>
/// <remarks>Measured over 32 sub-areas: a monster that lives in one is a twelfth or more of those met there, but for a few so rare that no hunt waits for them.</remarks>
internal sealed class MonsterCensus
{
    /// <summary>How many monsters met in a sub-area without one say it does not live there.</summary>
    public const int Enough = 100;

    private readonly HashSet<(long MapId, long ActorId)> _counted = [];
    private readonly Dictionary<int, int> _numbers = [];
    private readonly HashSet<(int SubAreaId, int MonsterId)> _met = [];
    private readonly HashSet<int> _toured = [];

    /// <summary>Counts the groups of a map, each once.</summary>
    /// <param name="subAreaId">The map's sub-area.</param>
    /// <param name="mapId">The map.</param>
    /// <param name="groups">Its groups.</param>
    public void Count(int subAreaId, long mapId, IEnumerable<MapMonsterGroup> groups)
    {
        foreach (var group in groups)
        {
            // A group's identifier is its map's alone.
            if (!_counted.Add((mapId, group.ActorId)))
                continue;

            _numbers[subAreaId] = _numbers.GetValueOrDefault(subAreaId) + group.Monsters.Length;

            foreach (var monster in group.Monsters)
                _met.Add((subAreaId, monster.MonsterId));
        }
    }

    /// <summary>Says a sub-area was gone through whole: what was not met there is not sought there again.</summary>
    /// <param name="subAreaId">The sub-area.</param>
    public void Tour(int subAreaId)
    {
        _toured.Add(subAreaId);
    }

    /// <summary>Tells whether a sub-area showed enough of its monsters, and never this one.</summary>
    /// <param name="subAreaId">The sub-area.</param>
    /// <param name="monsterId">The monster.</param>
    /// <returns>Whether it lacks it.</returns>
    public bool Lacks(int subAreaId, int monsterId)
    {
        return (_toured.Contains(subAreaId) || _numbers.GetValueOrDefault(subAreaId) >= Enough) && !_met.Contains((subAreaId, monsterId));
    }
}
