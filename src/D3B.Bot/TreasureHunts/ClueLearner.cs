using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Network;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;

namespace D3B.Bot.TreasureHunts;

/// <summary>Learns where the clues are from every session's hunts, whoever puts the flags: a stage that gives way to the next had them all right (D660).</summary>
internal sealed class ClueLearner : IGameObserver
{
    private readonly ClueBook _clues;
    private readonly ConditionalWeakTable<GameSession, TreasureHunt> _hunts = [];

    public ClueLearner(ClueBook clues)
    {
        _clues = clues;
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
            case TreasureHuntEndedEvent:
                _hunts.Remove(session);
                break;
            case TreasureHuntEvent said:
                var hunt = TreasureHunt.Of(said);

                if (_hunts.TryGetValue(session, out var before) && before.Type == hunt.Type && hunt.Stage == before.Stage + 1 && before.IsFlagged)
                    Learn(before);

                _hunts.AddOrUpdate(session, hunt);
                break;
        }
    }

    private void Learn(TreasureHunt stage)
    {
        foreach (var (step, mapId) in stage.Steps.Zip(stage.Flags))
        {
            if (step.Kind is HuntStepKind.Clue)
                _clues.Learn(step.Target, mapId);
        }
    }
}
