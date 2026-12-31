using D3B.Bot.Activities;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Engine.Criteria;
using D3B.Engine.World;

namespace D3B.Bot.Movement;

/// <summary>What shuts the way to maps no journey reaches, in the player's words (D766).</summary>
internal static class ShutWays
{
    /// <summary>Tells why no way leads to maps from where a character stands.</summary>
    /// <param name="bot">The character's bot.</param>
    /// <param name="maps">The maps sought.</param>
    /// <param name="rules">The rules its journeys follow.</param>
    /// <returns>
    /// The reason, and whether trying again changes nothing: a quest, an achievement or an object the character lacks. None when a
    /// way is open, or the character stands on no map of the world.
    /// </returns>
    public static (GameText Reason, bool IsFinal)? Of(BotActor bot, IReadOnlySet<long> maps, WorldPathRules rules)
    {
        var state = bot.State;

        if (state.MapId is not { } mapId || state.Cell is not { } cell || !bot.Maps.TryGet(mapId, out var map) || !bot.World.TryGetVertex(map, cell, out var from)
            || bot.World.TryFind(from, maps, rules, out _))
        {
            return null;
        }

        if (bot.World.FindClosed(from, maps, rules) is not { } way)
            return (Text("WayNone", GameTextValue.Map(mapId)), false);

        var at = GameTextValue.Map(way.MapId);

        if (way.Criterion is null)
            return (Text("WayNeedsSubscription", at), true);

        foreach (var condition in way.Criterion.Unmet(rules.Facts with { MapId = way.MapId }))
        {
            if (condition.Value is { } value && Needed(condition, (int)value, bot.Tables) is { } needed)
                return (Text(needed.Key, needed.Value, at), true);
        }

        return (Text("WayShut", at), way.Answer is CriterionAnswer.False);
    }

    /// <summary>Makes the failure of an activity none of whose maps can be reached: with what shuts the way, and final when trying again changes nothing.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="maps">The maps sought.</param>
    /// <param name="message">The failure, for the log.</param>
    /// <param name="otherwise">The reason shown when nothing says more.</param>
    /// <returns>The failure.</returns>
    public static ActivityException Failure(BotContext context, IEnumerable<long> maps, string message, GameText otherwise)
    {
        var why = Of(context.Actor, maps.ToHashSet(), WorldTravel.RulesOf(context));

        return new ActivityException(message, why?.Reason ?? otherwise) { IsFinal = why?.IsFinal ?? false };
    }

    private static (string Key, GameTextValue Value)? Needed(CriterionCondition condition, int value, GameTables tables)
    {
        switch (condition)
        {
            case { Code: "Qf" or "Qa", Comparison: '=' } when tables.Quests.TryGetQuest(value, out var quest):
                return ("WayNeedsQuest", GameTextValue.Named(quest.NameId));
            case { Code: "Qo", Comparison: '=' or '>' }:
                foreach (var asked in tables.Quests.Quests.Span)
                {
                    foreach (var objective in tables.Quests.ObjectivesOf(asked))
                    {
                        if (objective.Id == value)
                            return ("WayNeedsQuest", GameTextValue.Named(asked.NameId));
                    }
                }

                return null;
            case { Code: "OA", Comparison: '=' }:
                foreach (var achievement in tables.Achievements.Achievements.Span)
                {
                    if (achievement.Id == value)
                        return ("WayNeedsAchievement", GameTextValue.Named(achievement.NameId));
                }

                return null;
            case { Code: "PO", Comparison: '=' or '>' }:
                return ("WayNeedsItem", GameTextValue.Item(value));
            case { Code: "PL", Comparison: '>' }:
                return ("WayNeedsLevel", GameTextValue.Number(value));
            default:
                return null;
        }
    }

    private static GameText Text(string key, params GameTextValue[] values)
    {
        return GameText.Of(ActivityTexts.Text(key), values);
    }
}
