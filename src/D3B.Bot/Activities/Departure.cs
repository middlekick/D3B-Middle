using System.Collections.Frozen;
using D3B.Bot.Archmonsters;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Harvesting;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Quests;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Data;
using D3B.Data.Dungeons;
using D3B.Engine.World;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Activities;

/// <summary>Looks at a character before its activity starts: its kamas for the zaaps, its bags, its life, its keys and soul stones, the way to the zone (D674).</summary>
/// <remarks>
/// It says, it never forbids: what the character lacks may be on its way, and the activity answers for itself once started. What
/// the server did not list yet, such as the life, is not said. The way is sought as a journey seeks it, on the caller's thread:
/// the app looks off its own.
/// </remarks>
public static class Departure
{
    /// <summary>The kamas under which the zaaps are soon out of reach: a teleport across the world costs up to about this.</summary>
    public const long FewKamas = 1_000;

    /// <summary>The load from which the bags are said full.</summary>
    public const double NearlyFull = 0.9;

    /// <summary>The share of life under which it is said low.</summary>
    public const int LowLife = 50;

    private const int MostNamed = 3;

    private static bool UsesZaaps(object? settings)
    {
        return settings switch
        {
            FightSettings fight => fight.UseZaaps,
            HarvestSettings harvest => harvest.UseZaaps,
            DungeonSettings dungeon => dungeon.UseZaaps,
            SellSettings sell => sell.UseZaaps,
            QuestSettings quest => quest.UseZaaps,
            OcreSettings ocre => ocre.UseZaaps,
            _ => false,
        };
    }

    private static bool CapturesSouls(object? settings)
    {
        return settings is FightSettings { CaptureSouls: true } or DungeonSettings { CaptureSouls: true } or HarvestSettings { CaptureSouls: true, AiFights: true } or OcreSettings;
    }

    private static DepartureNote Fine(string key, params GameTextValue[] values)
    {
        return new DepartureNote(false, GameText.Of(ActivityTexts.Text(key), values));
    }

    private static DepartureNote Problem(string key, params GameTextValue[] values)
    {
        return new DepartureNote(true, GameText.Of(ActivityTexts.Text(key), values));
    }

    /// <summary>Looks at a character.</summary>
    /// <param name="bot">The character's bot.</param>
    /// <param name="activity">The activity it is about to run.</param>
    /// <param name="settings">Its settings.</param>
    /// <param name="services">The host's services.</param>
    /// <returns>What there is to say, the problems first.</returns>
    public static IReadOnlyList<DepartureNote> Check(BotActor bot, ActivityDefinition activity, object? settings, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(bot);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(services);

        var state = bot.State;
        var notes = new List<DepartureNote>();

        if (UsesZaaps(settings))
            notes.Add(state.Kamas < FewKamas ? Problem("DepartureFewKamas", GameTextValue.Number(state.Kamas)) : Fine("DepartureKamas", GameTextValue.Number(state.Kamas)));

        notes.AddRange(OfBody(bot));

        if (CapturesSouls(settings))
            notes.Add(state.Inventory.Values.Any(stack => stack.Quantity > 0 && SoulCapture.Stones.ContainsKey(stack.ItemId)) ? Fine("DepartureStone") : Problem("DepartureNoStone"));

        if (settings is DungeonSettings dungeons && services.GetService<GameTables>() is { } tables)
            notes.AddRange(OfDungeons(state, dungeons, tables.Dungeons));

        if (settings is HarvestSettings { Mode: HarvestMode.List } harvests && services.GetService<GameReferences>() is { } game)
            notes.AddRange(OfResources(state, harvests, game));

        var preview = activity.Settings.Preview(settings, services, [new PreviewPlayer(state.Name, state.Level ?? 0, state.Jobs.Values.ToDictionary(job => job.JobId, job => job.Level), state.MapId) { Prospecting = DropOdds.ProspectingOf(state) }]);

        if (preview is { Zone.IsEmpty: false } && preview.Zone.Select(map => map.MapId).ToFrozenSet() is var zone && RulesOf(bot, UsesZaaps(settings)) is { } rules)
        {
            var shut = zone.Contains(bot.State.MapId ?? 0) ? null : ShutWays.Of(bot, zone, rules);

            notes.Add(shut is { } why ? new DepartureNote(true, why.Reason) : Fine("DepartureWay"));
        }

        return [.. notes.OrderByDescending(note => note.IsProblem)];
    }

    private static IEnumerable<DepartureNote> OfBody(BotActor bot)
    {
        var state = bot.State;

        if (state.MaxWeight > 0)
        {
            var share = GameTextValue.Number((long)(state.Load * 100));

            yield return state.Load >= NearlyFull ? Problem("DepartureFull", share) : Fine("DepartureLoad", share);
        }

        if (bot.LifeAt(bot.Time.GetUtcNow()) is { } life && state.MaxLife is > 0 and var most && life * 100L / most is var left and < LowLife)
            yield return Problem("DepartureLife", GameTextValue.Number(left));
    }

    /// <summary>Looks at the followers of a team before it leaves (D800): what their bags and their life ask, and the keys each lacks that their leader does not carry for them.</summary>
    /// <param name="leader">The leader, whose spare keys go to its followers at the door (D569).</param>
    /// <param name="followers">The followers, in order.</param>
    /// <param name="settings">The settings of the leader's profile, if it plays an activity.</param>
    /// <param name="services">The host's services, for the game's tables.</param>
    /// <returns>What to say of each, the problems first.</returns>
    public static IReadOnlyDictionary<CharacterKey, IReadOnlyList<DepartureNote>> CheckFollowers(BotActor leader, IReadOnlyList<BotActor> followers, object? settings, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(leader);
        ArgumentNullException.ThrowIfNull(followers);
        ArgumentNullException.ThrowIfNull(services);

        var said = followers.ToDictionary(follower => follower.Key, follower => OfBody(follower).Where(note => note.IsProblem).ToList());

        if (settings is DungeonSettings dungeons && services.GetService<GameTables>()?.Dungeons is { } catalog)
        {
            foreach (var id in dungeons.Dungeons.Take(MostNamed))
            {
                if (!catalog.TryGetDungeon(id, out var dungeon))
                    continue;

                var spare = DungeonKeys.Spare(leader.State, catalog, dungeon);

                foreach (var follower in followers)
                {
                    if (DungeonKeys.Lacking(follower.State, catalog, dungeon) is [var lack, ..] lacking)
                        said[follower.Key].Add(DungeonKeys.TryCover(spare, lacking) ? Fine("DepartureKeyGiven", GameTextValue.Named(dungeon.NameId)) : Problem("DepartureNoKey", GameTextValue.Named(dungeon.NameId), GameTextValue.Item(lack.ItemId)));

                    if (follower.State.Level < dungeon.MinLevel)
                        said[follower.Key].Add(Problem("DepartureDungeonLevel", GameTextValue.Named(dungeon.NameId), GameTextValue.Number(dungeon.MinLevel)));
                }
            }
        }

        return said.ToDictionary(pair => pair.Key, IReadOnlyList<DepartureNote> (pair) => [.. pair.Value.OrderByDescending(note => note.IsProblem)]);
    }

    // The keys lacking, said a few at most: every dungeon of a long list may lack its own.
    private static IEnumerable<DepartureNote> OfDungeons(CharacterState state, DungeonSettings settings, DungeonCatalog catalog)
    {
        var said = 0;

        foreach (var id in settings.Dungeons)
        {
            if (said >= MostNamed)
                yield break;

            if (!catalog.TryGetDungeon(id, out var dungeon))
                continue;

            if (DungeonKeys.Lacking(state, catalog, dungeon) is [var lack, ..])
            {
                said++;

                yield return Problem("DepartureNoKey", GameTextValue.Named(dungeon.NameId), GameTextValue.Item(lack.ItemId));
            }

            if (state.Level < dungeon.MinLevel)
            {
                said++;

                yield return Problem("DepartureDungeonLevel", GameTextValue.Named(dungeon.NameId), GameTextValue.Number(dungeon.MinLevel));
            }
        }

        if (said is 0 && settings.Dungeons.Count > 0)
            yield return Fine("DepartureKeys");
    }

    private static IEnumerable<DepartureNote> OfResources(CharacterState state, HarvestSettings settings, GameReferences game)
    {
        // The professions not listed yet say nothing.
        if (state.Jobs.Count is 0)
            yield break;

        var said = 0;

        foreach (var resource in settings.Resources)
        {
            if (!game.TryGetSource(resource, out var source) || (state.Jobs.TryGetValue(source.JobId, out var job) ? job.Level : 1) >= source.Level || ++said > MostNamed)
                continue;

            yield return Problem("DepartureJobLevel", GameTextValue.Item(resource), GameTextValue.Job(source.JobId), GameTextValue.Number(source.Level));
        }

        if (said is 0 && settings.Resources.Count > 0)
            yield return Fine("DepartureJobs");
    }

    // The rules a journey from where the character stands would follow; none when no way can be told from there.
    private static WorldPathRules? RulesOf(BotActor bot, bool zaaps)
    {
        var state = bot.State;

        return state.IsInHavenBag || state.IsFighting || state.MapId is not { } mapId || state.Cell is not { } cell || !bot.Maps.TryGet(mapId, out var map) || !bot.World.TryGetVertex(map, cell, out _)
            ? null
            : new WorldPathRules
            {
                Facts = WorldTravel.JourneyFactsOf(state, bot.Time.GetUtcNow()),
                KnownZaaps = zaaps ? state.KnownZaaps : FrozenSet<long>.Empty,
                Kamas = state.Kamas,
                NoNpcWays = bot.NoNpcWays,
                NoTeleportFrom = bot.NoTeleportFrom,
            };
    }
}
