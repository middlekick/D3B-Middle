using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Network;
using D3B.Data.Banks;
using D3B.Data.Quests;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;
using Google.Protobuf;

namespace D3B.Bot.Quests;

/// <summary>Learns from every session how the quests' objectives are met and where the notices hang, whoever plays (D664, D665).</summary>
/// <remarks>
/// The server says an objective met in the millisecond of what met it, measured: the last thing done then is what did it. What fights
/// meet teaches nothing here, nor what is crafted: only the kinds that ask for a place, an NPC or an element are kept.
/// </remarks>
internal sealed class QuestLearner : IGameObserver
{
    /// <summary>How long after an action an objective met is still its doing.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(3);

    private readonly QuestBook _book;
    private readonly Func<QuestCatalog> _quests;
    private readonly TimeProvider _time;
    private readonly ConditionalWeakTable<GameSession, Presence> _presences = [];

    public QuestLearner(QuestBook book, Func<QuestCatalog> quests, TimeProvider time)
    {
        _book = book;
        _quests = quests;
        _time = time;
    }

    /// <inheritdoc/>
    public void OnSessionStarted(GameSession session)
    {
    }

    /// <inheritdoc/>
    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (frame.IsRead)
            Learn(session, frame.Content, direction is not RelayDirection.FromServer);
    }

    /// <inheritdoc/>
    public void OnSent(GameSession session, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (frame.IsRead)
            Learn(session, frame.Content, true);
    }

    private void Learn(GameSession session, IMessage message, bool isRequest)
    {
        var presence = _presences.GetOrCreateValue(session);

        lock (presence)
        {
            if (isRequest)
                Ask(presence, message);
            else
                Hear(presence, message);
        }
    }

    private void Ask(Presence presence, IMessage message)
    {
        switch (message)
        {
            case NpcActionRequest { Action: Banker.TalkAction } talk when presence.Npcs.TryGetValue(talk.NpcActorId, out var npcId):
                presence.Act(_time.GetUtcNow(), npcId, 0);
                break;
            case NpcDialogReplyRequest reply when presence.NpcId > 0:
                presence.Replies.Add(reply.ReplyId);
                presence.At = _time.GetUtcNow();
                break;
            case InteractiveUseRequest use:
                presence.Act(_time.GetUtcNow(), 0, use.ElementId);
                break;

            // The notice opened is the element used last: the client's table names no start for its quest.
            case WantedNoticeRequest notice when presence is { MapId: { } mapId, ElementId: > 0 } && _quests().TryGetQuest(notice.QuestId, out var quest) && quest.CategoryId is QuestCategory.Wanted:
                _book.Learn(new WantedNotice(mapId, presence.ElementId, notice.QuestId));
                break;
        }
    }

    private void Hear(Presence presence, IMessage message)
    {
        switch (message)
        {
            case MapCurrentEvent current:
                // The map come to is what met an objective a door or a reply led to: what was done before it stays told apart.
                presence.MapId = current.MapId;
                presence.Npcs.Clear();
                presence.Act(_time.GetUtcNow(), 0, 0);
                break;
            case MapInformationEvent information when information.MapId == presence.MapId:
                presence.Npcs.Clear();
                See(presence, MapNpc.In(information.Actors));
                break;
            case MapActorShownEvent shown:
                See(presence, MapNpc.In(shown.Actors));
                break;
            case QuestObjectiveMetEvent met when presence.MapId is { } mapId && _time.GetUtcNow() - presence.At <= Window && IsTaught(met.QuestId, met.ObjectiveId):
                _book.Learn(new QuestLesson(met.ObjectiveId, mapId, presence.NpcId, presence.ElementId, [.. presence.Replies]));
                break;
        }
    }

    private bool IsTaught(int questId, int objectiveId)
    {
        var quests = _quests();

        if (!quests.TryGetQuest(questId, out var quest) || quest.CategoryId is QuestCategory.Almanax)
            return false;

        foreach (var objective in quests.ObjectivesOf(quest))
        {
            if (objective.Id == objectiveId)
                return objective.IsPlaced && QuestPlanner.PreyOf(quest, objective) <= 0;
        }

        return false;
    }

    private static void See(Presence presence, ImmutableArray<MapNpc> npcs)
    {
        foreach (var npc in npcs)
            presence.Npcs[npc.ActorId] = npc.NpcId;
    }

    /// <summary>What a session did last.</summary>
    private sealed class Presence
    {
        public long? MapId { get; set; }

        public Dictionary<int, int> Npcs { get; } = [];

        public int NpcId { get; private set; }

        public int ElementId { get; private set; }

        public List<int> Replies { get; } = [];

        public DateTimeOffset At { get; set; }

        public void Act(DateTimeOffset now, int npcId, int elementId)
        {
            NpcId = npcId;
            ElementId = elementId;
            At = now;
            Replies.Clear();
        }
    }
}
