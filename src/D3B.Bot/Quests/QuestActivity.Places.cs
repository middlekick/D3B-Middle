using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Npcs;
using D3B.Bot.Runtime;
using D3B.Data.Quests;
using D3B.Data.World;

namespace D3B.Bot.Quests;

/// <content>Where it goes and what it does there: the elements tried, the NPCs talked to, the replies given.</content>
public sealed partial class QuestActivity
{
    private async Task MeetAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        if (objective.TakesItems && await GatherAsync(context, quest, attempt, cancellationToken).ConfigureAwait(false))
            return;

        Publish(GameText.Of(QuestTexts.Text("DoingTalk"), NameOf(quest)));

        var here = context.State.MapId ?? 0;

        if (attempt.Visited.Contains(here) || !context.State.Npcs.Values.Any(npc => npc.NpcId == objective.Target))
        {
            if (!await GoAsync(context, attempt, places, cancellationToken).ConfigureAwait(false))
                Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNoNpc"), NameOf(quest)));

            return;
        }

        await TalkAsync(context, attempt, objective.Target, Meets(context, quest, objective), state => !IsActive(state, quest.Id, objective.Id), cancellationToken).ConfigureAwait(false);

        if (attempt.Talks < MostTalks || !IsActive(context.State, quest.Id, objective.Id))
            return;

        // An NPC may stand on several maps, and have what is sought to say on the objective's own alone.
        if (objective.MapId > 0 && objective.MapId != here && attempt.Visited.Add(here))
            attempt.Talks = 0;
        else
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNoReply"), NameOf(quest)));
    }

    private static Func<NpcReplyMark, bool> Meets(BotContext context, Quest quest, QuestObjective objective)
    {
        return mark => mark.Type is NpcReplyMark.MeetsObjectives && mark.Ids.Any(id => id == objective.Id || IsActive(context.State, quest.Id, id))
            || mark.Type is NpcReplyMark.FinishesStep && context.State.Quests.TryGetValue(quest.Id, out var progress) && progress.StepId is { } step && mark.Ids.Contains(step);
    }

    private async Task DiscoverAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        // A dungeon's room is come to through the dungeon: its way out for one (D679).
        if (objective.Kind is QuestObjectiveKind.DiscoverMap && _planner.DungeonAt(objective.MapId) is { } id && !attempt.IsHunted && _tables.Dungeons.TryGetDungeon(id, out var dungeon))
        {
            await DelveAsync(context, quest, objective, attempt, dungeon, cancellationToken).ConfigureAwait(false);

            return;
        }

        Publish(GameText.Of(QuestTexts.Text("DoingGo"), NameOf(quest)));

        var sought = objective.Kind is QuestObjectiveKind.DiscoverMap
            ? places
            : [_world.Atlas.Positions.ToArray().Where(position => position.SubAreaId == objective.Target && _world.Graph.Contains(position.MapId)).Select(position => position.MapId).ToHashSet()];

        // One map of a sub-area discovers it: the server says so as the character comes in.
        if (context.State.MapId is { } here && sought.Any(maps => maps.Contains(here)) && await IsMetAsync(context, quest, objective, cancellationToken).ConfigureAwait(false))
            return;

        if (attempt.Visited.Count > MostTalks || !await GoAsync(context, attempt, sought, cancellationToken).ConfigureAwait(false))
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideUnreachable"), NameOf(quest)));
    }

    // An objective said by a text alone: on its map, the NPCs whose replies the server marks for it, then the elements that are
    // neither a door nor a craft's, each once. Bringing a notice's monster back is one of them, and so is praying at an altar.
    private async Task TryPlaceAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        // Words that name what to beat or to bring, and no place: that is fought for first, not looked for among the NPCs (D677). One said
        // to be somewhere is looked for there first, unless it asks for a fight (D729).
        if (objective.MapId is 0 && (objective.X is QuestObjective.NoCoordinate || attempt.Lead is { IsFight: true }) && await HuntWordsAsync(context, quest, objective, attempt, attempt.Lead?.Prey ?? [], cancellationToken).ConfigureAwait(false))
            return;

        Publish(GameText.Of(QuestTexts.Text("DoingTry"), NameOf(quest), objective.Kind is QuestObjectiveKind.Free ? GameTextValue.Named(objective.Target) : GameTextValue.Of("")));

        // A reply may start the fight at once.
        if (attempt.Lead is { IsFight: true } && await RestAsync(context, cancellationToken).ConfigureAwait(false))
            return;

        var state = context.State;

        bool IsToSee(long map)
        {
            return attempt.Sure.Contains(map) && !attempt.Visited.Contains(map);
        }

        // Where the objective is said to be met comes before whoever stands on the way there (D729).
        if (state.MapId is { } there && !IsToSee(there) && places.Any(maps => maps.Any(IsToSee))
            && await GoAsync(context, attempt, [.. places.Select(maps => maps.Where(IsToSee).ToHashSet())], cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (state.MapId is { } mapId && places.Any(maps => maps.Contains(mapId)) && !attempt.Visited.Contains(mapId))
        {
            // Only where the objective is said to be met: elsewhere the character would touch whatever a town has. There, what can be used
            // comes before the NPCs no one named (D729).
            var untouched = attempt.Sure.Contains(mapId)
                ? state.Elements.Values.FirstOrDefault(element => !_doors.Value.Contains(element.ElementId) && element.EnabledSkills.Any(IsPlain) && !attempt.Used.Contains(element.ElementId))
                : null;

            if (NextNpc(state, attempt, mapId, isNamed: untouched is not null) is { } npc)
            {
                // One that has more to say is talked to again: its next branch may be the one.
                if (await TalkAsync(context, attempt, npc.NpcId, Meets(context, quest, objective), now => !IsActive(now, quest.Id, objective.Id), cancellationToken).ConfigureAwait(false)
                    && attempt.TalksWith.GetValueOrDefault((mapId, npc.NpcId)) < MostReplies)
                {
                    attempt.Met.Remove((mapId, npc.ActorId));
                }

                return;
            }

            // The element that met it before is used whatever it is, a door or a craft's: the player showed it.
            if (attempt.Lesson is { ElementId: > 0 and var shown } && state.Elements.TryGetValue(shown, out var taught) && taught.EnabledSkills is [var skill, ..] && attempt.Used.Add(shown))
            {
                await context.UseAsync(shown, skill.SkillId, cancellationToken).ConfigureAwait(false);

                await CloseUseAsync(context, quest, objective.Id, cancellationToken).ConfigureAwait(false);

                return;
            }

            if (untouched is { } found)
            {
                attempt.Used.Add(found.ElementId);
                await context.UseAsync(found.ElementId, found.EnabledSkills.First(IsPlain).SkillId, cancellationToken).ConfigureAwait(false);

                await CloseUseAsync(context, quest, objective.Id, cancellationToken).ConfigureAwait(false);

                return;
            }
        }

        if (await GoAsync(context, attempt, places, cancellationToken).ConfigureAwait(false))
            return;

        // Nothing there: what the guide says to fight, or the monsters that live where it was sought, are the last lead.
        if (await HuntWordsAsync(context, quest, objective, attempt, [.. attempt.Lead?.Prey ?? [], .. attempt.Lead?.GuidedPrey ?? []], cancellationToken).ConfigureAwait(false))
            return;

        if (objective.IsFight && !attempt.IsHunted && _planner.LairsOf(objective.Target).Count > 0)
            attempt.IsHunted = true;
        else
            Shut(objective.Id, ManualReason(quest, objective));
    }

    // Fights what the objective's words name, where it is said to be, or what drops the item they name: false when they name nothing to
    // fight for, or once it lasted too long (D677). The server alone says when it is enough.
    private async Task<bool> HuntWordsAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<int> prey, CancellationToken cancellationToken)
    {
        if (attempt.IsHunted || attempt.Lead is not { } lead)
            return false;

        if (attempt.Hunt is null)
        {
            var near = _planner.AreasOf(lead, objective.MapId);
            var monsters = prey.Where(monster => _planner.LairsOf(monster).Any(near.Contains)).ToList();
            var areas = monsters.SelectMany(_planner.LairsOf).Where(near.Contains).Distinct().ToList();

            // A family lives everywhere, a monster named whole where the game says.
            if (monsters.Count is 0 && prey.Count is > 0 and <= MostAlike)
            {
                monsters = [.. prey.Where(monster => _planner.LairsOf(monster).Count > 0)];
                areas = [.. monsters.SelectMany(_planner.LairsOf).Distinct()];
            }

            if (monsters.Count is 0)
            {
                monsters = [.. lead.Items.Where(item => Carried(context.State, item) is 0).SelectMany(item => DroppersOf(context, item)).Where(monster => _planner.LairsOf(monster).Count > 0).Distinct()];
                areas = [.. monsters.SelectMany(_planner.LairsOf).Distinct()];

                if (areas.Exists(near.Contains))
                    areas.RemoveAll(area => !near.Contains(area));
            }

            if (monsters.Count is 0)
                return false;

            attempt.HuntSince = context.Time.GetUtcNow();
            attempt.Sought = monsters;
            attempt.Hunt = HuntFor(monsters, areas, 1);
        }

        Publish(GameText.Of(QuestTexts.Text("DoingHunt"), NameOf(quest), GameTextValue.Named(_tables.Monsters.TryGetMonster(attempt.Sought[0], out var monster) ? monster.NameId : 0)));

        if (await StepHuntAsync(context, attempt, attempt.Hunt, cancellationToken).ConfigureAwait(false))
            return true;

        attempt.IsHunted = true;
        attempt.Hunt = null;

        return false;
    }

    // A skill of no profession: the client's table files under the first job those anyone has.
    private bool IsPlain(ElementSkill skill)
    {
        return !_tables.Jobs.TryGetSkill(skill.SkillId, out var known) || known is { JobId: <= 1, GatheredItemId: <= 0 };
    }

    // What a use opened, a storage or a zaap's list, is left when it met nothing; a text to read always is, for the server refuses every
    // walk while it is open (D725).
    private static async Task CloseUseAsync(BotContext context, Quest quest, int objectiveId, CancellationToken cancellationToken)
    {
        var isMet = await context.WaitUntilAsync(state => !IsActive(state, quest.Id, objectiveId), _metDelay, cancellationToken).ConfigureAwait(false);

        if (context.State.Document is not null || (!isMet && context.State.IsInDialog))
            await Recovery.SettleAsync(context, cancellationToken).ConfigureAwait(false);
    }

    private static Task<bool> IsMetAsync(BotContext context, Quest quest, QuestObjective objective, CancellationToken cancellationToken)
    {
        return context.WaitUntilAsync(state => !IsActive(state, quest.Id, objective.Id), _metDelay, cancellationToken);
    }

    // Goes to the nearest map left to look on, the surest places first: false once none is, the guide's among them.
    private async Task<bool> GoAsync(BotContext context, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        if (context.State.MapId is { } here && places.Any(maps => maps.Contains(here)))
        {
            // Measured: whom an objective asks for next stood on the very map it began on, shown only as the character came in again.
            if (attempt.Origin == here && NeighborsOf(here) is { Count: > 0 } around)
            {
                attempt.Origin = 0;

                if (await context.TravelAsync(around, cancellationToken).ConfigureAwait(false) is TravelOutcome.Arrived)
                    return true;
            }

            attempt.Visited.Add(here);
        }

        var left = places.Select(maps => maps.Where(map => !attempt.Visited.Contains(map)).ToHashSet()).FirstOrDefault(maps => maps.Count > 0);

        if (left is null || (attempt.Page is not null && ++attempt.Journeys > MostGuided))
            return attempt.Guided is null && _guide is not null;

        switch (await context.TravelAsync(left, cancellationToken).ConfigureAwait(false))
        {
            case TravelOutcome.Arrived:
                attempt.FailedJourneys = 0;
                break;
            // A room of a quest's own has no way out on the map: an element or someone there opens it.
            case TravelOutcome.NoPath when context.State.MapId is { } room && !_world.Graph.Contains(room) && await LeaveRoomAsync(context, attempt, cancellationToken).ConfigureAwait(false):
                break;
            case TravelOutcome.NoPath:
                attempt.Visited.UnionWith(left);
                break;
            case TravelOutcome.Failed when ++attempt.FailedJourneys >= MostFailedJourneys:
                attempt.FailedJourneys = 0;
                attempt.Visited.UnionWith(left);
                break;
        }

        return true;
    }

    // The maps next to one that lead back to it, by ways open to all: a temple's door leaves the character far from there.
    private HashSet<long> NeighborsOf(long mapId)
    {
        var graph = _world.Graph;
        var around = new HashSet<long>();

        bool Leads(WorldEdge edge)
        {
            foreach (var transition in graph.TransitionsOf(edge))
            {
                if (graph.CriterionOf(transition) is null)
                    return true;
            }

            return false;
        }

        for (var zone = 0; zone <= WorldVertex.MaxZone; zone++)
        {
            if (!graph.TryGetVertex(mapId, zone, out var vertex))
                continue;

            foreach (var edge in graph.EdgesFrom(vertex))
            {
                if (Leads(edge) && graph.EdgesFrom(edge.To).ToArray().Any(back => back.To == vertex && Leads(back)))
                    around.Add(graph.Vertices.Span[edge.To].MapId);
            }
        }

        around.Remove(mapId);

        return around;
    }

    // Tries what may lead out, each thing once: false once nothing is left.
    private async Task<bool> LeaveRoomAsync(BotContext context, QuestAttempt attempt, CancellationToken cancellationToken)
    {
        var state = context.State;

        if (state.Elements.Values.FirstOrDefault(element => element.EnabledSkills.Length > 0 && attempt.Used.Add(element.ElementId)) is { } way)
        {
            await context.UseAsync(way.ElementId, way.EnabledSkills[0].SkillId, cancellationToken).ConfigureAwait(false);

            if (!await context.WaitUntilAsync(now => now.MapId != state.MapId, _metDelay, cancellationToken).ConfigureAwait(false) && context.State.IsInDialog)
                await Recovery.SettleAsync(context, cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (state.MapId is not { } mapId || NextNpc(state, attempt, mapId) is not { } npc)
            return false;

        await TalkAsync(context, attempt, npc.NpcId, _ => false, now => now.MapId != mapId, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // Tells whether the NPC has replies left to try.
    private async Task<bool> TalkAsync(BotContext context, QuestAttempt attempt, int npcId, Func<NpcReplyMark, bool> wanted, Func<CharacterState, bool> reached, CancellationToken cancellationToken)
    {
        var given = new HashSet<int>();
        var isMarked = false;
        var isGiven = false;
        var tried = attempt.Replies.Values.Count(times => times > 0);
        var mapId = context.State.MapId;

        int? Next(NpcDialog dialog)
        {
            if (given.Count >= MostReplies)
                return null;

            isMarked |= dialog.Marks.Any(wanted);
            attempt.Questions.Add((npcId, dialog.MessageId));

            // An NPC often offers the next quest as it ends one: taken there and then when it is wanted too.
            // What the player answered here is answered again, though the server marks the reply for something else.
            if (!dialog.Marks.Any(wanted) && attempt.Lesson is { } lesson && lesson.NpcId == npcId && dialog.Replies.FirstOrDefault(reply => lesson.Replies.Contains(reply) && !given.Contains(reply)) is > 0 and var shown)
            {
                given.Add(shown);

                return shown;
            }

            var reply = Reply(attempt, dialog, wanted, given, mark => mark.Type is NpcReplyMark.StartsQuest && mark.Ids.Any(id => IsTaken(context.State, id)), _reader, mapId is { } here && attempt.Sure.Contains(here));

            if (reply is { } next)
            {
                given.Add(next);
                isGiven |= dialog.Marks.Any(wanted);
            }

            return reply;
        }

        attempt.Talks++;

        // Measured: an NPC refused twice in the second the character came in, and answered the third time.
        if (await context.TalkAsync(npcId, Next, cancellationToken).ConfigureAwait(false) is NpcTalkOutcome.Refused or NpcTalkOutcome.NoAnswer)
            await Task.Delay(_metDelay, context.Time, cancellationToken).ConfigureAwait(false);
        else if (!await context.WaitUntilAsync(reached, _metDelay, cancellationToken).ConfigureAwait(false) && (isMarked ? isGiven && ++attempt.Vain >= MostVain : attempt.Replies.Values.All(times => times > 0)))
            attempt.Talks = MostTalks;
        else if (attempt.Replies.Values.Count(times => times > 0) > tried)
            attempt.Talks--;

        if (mapId is { } from)
            attempt.TalksWith[(from, npcId)] = attempt.TalksWith.GetValueOrDefault((from, npcId)) + 1;

        // Where a reply led is where the quest goes on.
        if (attempt.ObjectiveId > 0 && context.State is { MapId: { } now, IsFighting: false } && now != mapId)
            attempt.Rooms.Add(now);

        return attempt.Replies.Any(reply => reply.Value is 0 && attempt.Questions.Contains((npcId, reply.Key.MessageId)));
    }

    // Taken as it is offered only when nothing else is under way, and nothing of it is still to be looked up (D662).
    private bool IsTaken(CharacterState state, int questId)
    {
        return _settings.StartNew && _wanted.Contains(questId) && !state.Quests.Keys.Any(id => _wanted.Contains(id) && !_passed.Contains(id))
            && _quests.TryGetQuest(questId, out var quest) && IsLeft(state, quest) && (_settings.StartUnled || !_planner.NeedsGuide(quest));
    }

    // The reply the server marks for what is sought; else the one the guide quotes, else one that goes on, the least given first: a branch
    // not tried may lie behind one given already. Where an objective is said to be met, the reply that starts its fight or leads to its
    // room comes with them (D678). One that takes something, a price or an object, or does what was never measured, is given only when the guide says so.
    private static int? Reply(QuestAttempt attempt, NpcDialog dialog, Func<NpcReplyMark, bool> wanted, HashSet<int> given, Func<NpcReplyMark, bool> chained, QuestReader? reader, bool isSure)
    {
        if ((dialog.Marks.FirstOrDefault(wanted) ?? dialog.Marks.FirstOrDefault(chained)) is { } marked)
            return marked.ReplyId;

        bool IsQuoted(int reply)
        {
            return attempt.Lead is { Replies.Count: > 0 } lead && reader?.ReplyOf(reply) is { Length: > 0 } text && lead.Replies.Contains(text);
        }

        // A fight comes first when one is asked for, last otherwise; so does a journey, which leaves the dialog's other branches behind.
        int RankOf(int reply)
        {
            var types = dialog.Marks.Where(mark => mark.ReplyId == reply).Select(mark => mark.Type).Where(type => !NpcReplyMark.Harmless.Contains(type)).ToList();

            return IsQuoted(reply) ? 0
                : types.Count is 0 ? 2
                : attempt.ObjectiveId is 0 || types.Exists(type => type is not NpcReplyMark.StartsFight && !NpcReplyMark.Moves.Contains(type)) ? Never
                : types.Contains(NpcReplyMark.StartsFight) && attempt.Lead is { IsFight: true } ? 1
                : isSure ? 3 : Never;
        }

        var open = dialog.Replies.Select(reply => (Reply: reply, Rank: RankOf(reply))).Where(reply => reply.Rank < Never).ToList();

        foreach (var (reply, _) in open)
            attempt.Replies.TryAdd((dialog.MessageId, reply), 0);

        open.RemoveAll(reply => given.Contains(reply.Reply));

        if (open.Count is 0 || attempt.Replies.Values.All(times => times > 0))
            return null;

        var next = open.MinBy(reply => (attempt.Replies[(dialog.MessageId, reply.Reply)], reply.Rank)).Reply;

        attempt.Replies[(dialog.MessageId, next)]++;

        return next;
    }
}
