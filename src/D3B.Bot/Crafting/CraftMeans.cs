using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;
using D3B.Bot.Movement;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.Maps;
using D3B.Data.World;

namespace D3B.Bot.Crafting;

/// <summary>What the host has to get an item with, for the activities that need one: the workshops, the prices, and the harvests and hunts they lead (D704).</summary>
public sealed class CraftMeans
{
    private readonly GameWorld _world;
    private readonly GameMaps _maps;
    private readonly HarvestSightings _sightings;
    private readonly GraphicSkills _graphics;
    private readonly GraphicPlaces _places;
    private readonly Regrowths _regrowths;
    private readonly TimeProvider _time;
    private readonly BankingPreferences _banking;

    /// <summary>Gets the pack's tables.</summary>
    public GameTables Tables { get; }

    /// <summary>Gets where the workshops stand.</summary>
    public WorkshopDirectory Workshops { get; }

    /// <summary>Gets what each item is worth.</summary>
    public PriceBook Prices { get; }

    /// <summary>Gets when the characters bank, and by which ways.</summary>
    public BankingPreferences Banking => _banking;

    /// <summary>Initializes a new instance of the <see cref="CraftMeans"/> class.</summary>
    /// <param name="world">The pack's world.</param>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="maps">The pack's maps.</param>
    /// <param name="sightings">What the host's bots saw of the maps.</param>
    /// <param name="graphics">What the host learned of the maps' graphics.</param>
    /// <param name="places">Where each graphic is drawn.</param>
    /// <param name="regrowths">What the host learned of the resources' growing back.</param>
    /// <param name="prices">What each item is worth.</param>
    /// <param name="time">The bots' clock.</param>
    /// <param name="banking">The host's banking.</param>
    public CraftMeans(GameWorld world, GameTables tables, GameMaps maps, HarvestSightings sightings, GraphicSkills graphics, GraphicPlaces places, Regrowths regrowths, PriceBook prices, TimeProvider time, BankingPreferences? banking = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(sightings);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(regrowths);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(time);

        _world = world;
        _maps = maps;
        _sightings = sightings;
        _graphics = graphics;
        _places = places;
        _regrowths = regrowths;
        _time = time;
        _banking = banking ?? new BankingPreferences();
        Tables = tables;
        Prices = prices;
        Workshops = new WorkshopDirectory(world, tables, places, graphics);
    }

    /// <summary>Tells whether the character's professions gather an item, somewhere the host knows.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether they do.</returns>
    public bool MayHarvest(CharacterState state, int itemId)
    {
        ArgumentNullException.ThrowIfNull(state);

        var skills = Tables.Jobs.Skills.ToArray()
            .Where(skill => skill.GatheredItemId == itemId && (skill.JobId is Job.Base || (state.Jobs.TryGetValue(skill.JobId, out var job) && job.Level >= skill.MinLevel)))
            .Select(skill => skill.Id)
            .ToHashSet();

        return skills.Count > 0 && (_world.Atlas.Harvestables.Span.Contains(itemId) || _places.MapsOffering(skills, _graphics).Count > 0);
    }

    /// <summary>Makes the harvest of one item, wherever suits the character.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="useZaaps">Whether its journeys may take a zaap.</param>
    /// <returns>The harvest.</returns>
    public BotActivity HarvestOf(int itemId, bool useZaaps)
    {
        return new HarvestActivity(
            new HarvestSettings
            {
                Resources = [itemId],
                Place = HarvestPlace.Automatic,
                UseZaaps = useZaaps,
                RestartAfterFailure = false,

                // What is harvested stays in the bags: the craft needs it there.
                OwnBanking = true,
                FullAt = BankingPreferences.MostFullAt,
            },
            _world,
            Tables,
            _maps,
            _sightings,
            _graphics,
            _places,
            _regrowths,
            _time,
            banking: _banking);
    }

    /// <summary>Tells whether monsters drop an item whatever the character's quests.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether some do.</returns>
    public bool MayFight(int itemId)
    {
        return DroppersOf(itemId).Count > 0;
    }

    /// <summary>Makes the hunt for what drops an item, where the character gets the most of it.</summary>
    /// <param name="context">The step's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="amount">How many are sought.</param>
    /// <param name="useZaaps">Whether its journeys may take a zaap.</param>
    /// <returns>The hunt, or <see langword="null"/> when the character may fight nothing that drops it.</returns>
    public BotActivity? HuntOf(BotContext context, int itemId, int amount, bool useZaaps)
    {
        ArgumentNullException.ThrowIfNull(context);

        var state = context.State;
        var now = context.Time.GetUtcNow();
        var ranking = DropPlanner.Rank(new FightSettings(), _world.Atlas, _world.Graph, Tables.Monsters, Tables.Drops, WorldTravel.FactsOf(state, now), state.IsSubscribedAt(now), new Dictionary<int, int> { [itemId] = amount }, DropOdds.ProspectingOf(state))
            .Where(place => !Tables.Dungeons.SubAreas.Span.Contains(place.SubAreaId))
            .ToList();

        if (ranking.Count is 0)
            return null;

        var drawn = PlaceRotation.Draw(ranking, [ranking[0].SubAreaId], 1, SubAreaReach.Of(context, _world.Atlas), Random.Shared);

        return new FightActivity(
            new FightSettings
            {
                Mode = FightMode.Chosen,
                Monsters = DroppersOf(itemId),
                Place = FightPlace.Chosen,
                SubAreas = drawn.Count > 0 ? [.. drawn] : [ranking[0].SubAreaId],
                IsolatedMaps = true,
                UseZaaps = useZaaps,
                GoOnFull = true,
            },
            _world,
            Tables,
            banking: _banking);
    }

    private List<int> DroppersOf(int itemId)
    {
        return [.. Tables.Drops.DropsOfItem(itemId).Where(drop => Tables.Drops.CriterionOf(drop) is null).Select(drop => drop.MonsterId).Distinct()];
    }
}
