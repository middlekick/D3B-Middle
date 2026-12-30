using System.Runtime.CompilerServices;
using D3B.Bot.Network;
using D3B.Data.Monsters;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;

namespace D3B.Bot.Archmonsters;

/// <summary>Notes every archmonster any session's maps show, whoever plays (D710).</summary>
internal sealed class ArchmonsterLearner : IGameObserver
{
    private readonly ArchmonsterSightings _sightings;
    private readonly Func<MonsterCatalog> _monsters;
    private readonly TimeProvider _time;
    private readonly ConditionalWeakTable<GameSession, StrongBox<long>> _maps = [];

    /// <summary>Initializes a new instance of the <see cref="ArchmonsterLearner"/> class.</summary>
    /// <param name="sightings">Where the sightings go.</param>
    /// <param name="monsters">Gets the pack's monsters, read as the first group is shown.</param>
    /// <param name="time">The bots' clock.</param>
    public ArchmonsterLearner(ArchmonsterSightings sightings, Func<MonsterCatalog> monsters, TimeProvider time)
    {
        _sightings = sightings;
        _monsters = monsters;
        _time = time;
    }

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (direction is not RelayDirection.FromServer || !frame.IsRead)
            return;

        switch (frame.Content)
        {
            case MapInformationEvent information:
                _maps.AddOrUpdate(session, new StrongBox<long>(information.MapId));
                See(information.MapId, information.Actors);
                break;
            case MapActorShownEvent shown when _maps.TryGetValue(session, out var map):
                See(map.Value, shown.Actors);
                break;
        }
    }

    private void See(long mapId, IEnumerable<Actor> actors)
    {
        foreach (var actor in actors)
        {
            if (actor.Information?.Roleplay?.MonsterGroup?.Monsters is not { Main: { } main } group)
                continue;

            GroupMonster[] members = [main, .. group.Others];

            foreach (var member in members)
            {
                if (_monsters().TryGetMonster(member.MonsterId, out var monster) && (monster.Properties & MonsterProperties.IsMiniBoss) is not 0)
                    _sightings.Note(new ArchmonsterSighting(member.MonsterId, mapId, _time.GetUtcNow(), members.Max(other => other.Level), members.Length));
            }
        }
    }
}
