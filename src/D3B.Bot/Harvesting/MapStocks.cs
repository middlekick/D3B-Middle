using System.Collections.Frozen;
using D3B.Bot.Interactives;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.Maps;

namespace D3B.Bot.Harvesting;

/// <summary>What each map gives to gather: what a bot saw of it, else what its elements' graphics, learned elsewhere, foretell (D653).</summary>
/// <remarks>
/// The client's files draw every map's elements but do not say what each gives. Measured on 2026-12-29 on the owner's host: of
/// 37,566 elements on 8,599 maps of the world, the graphics it had learned tell 74 %.
/// </remarks>
public sealed class MapStocks
{
    private readonly GameMaps _maps;
    private readonly JobCatalog _jobs;
    private readonly HarvestSightings _sightings;
    private readonly GraphicSkills _graphics;

    /// <summary>Initializes a new instance of the <see cref="MapStocks"/> class.</summary>
    /// <param name="maps">The maps, whose elements each has a graphic.</param>
    /// <param name="tables">The pack's tables: the professions' skills, each gathering a resource.</param>
    /// <param name="sightings">What the host's bots saw of the maps.</param>
    /// <param name="graphics">What the host learned of the graphics.</param>
    public MapStocks(GameMaps maps, GameTables tables, HarvestSightings sightings, GraphicSkills graphics)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(sightings);
        ArgumentNullException.ThrowIfNull(graphics);

        _maps = maps;
        _jobs = tables.Jobs;
        _sightings = sightings;
        _graphics = graphics;
    }

    /// <summary>Tells what a map gives.</summary>
    /// <param name="mapId">The map.</param>
    /// <returns>Its resources; <see cref="MapStock.Empty"/> for a map the pack lacks and no bot saw.</returns>
    public MapStock Of(long mapId)
    {
        // A sighting that names resources without its elements says nothing of how many.
        if (_sightings.TryGet(mapId, out var sighting) && !sighting.Elements.IsDefault && (sighting.Elements.Length > 0 || sighting.Resources.Count is 0))
            return new MapStock(Counted(sighting.Elements.Select(element => (element.ElementId, element.ItemId)).Distinct().Select(pair => pair.ItemId)), 0, true);

        if (!_maps.TryGet(mapId, out var map))
            return MapStock.Empty;

        var given = new List<int>();
        var unknown = 0;

        foreach (var element in map.Interactives.Span)
        {
            if (_graphics.TryGet(element.GfxId, out var skills))
                given.AddRange(skills.Select(GatheredBy).Where(item => item != Skill.NoItem).Distinct());
            else
                unknown++;
        }

        return new MapStock(Counted(given), unknown, false);
    }

    private static FrozenDictionary<int, int> Counted(IEnumerable<int> items)
    {
        return items.CountBy(item => item).ToFrozenDictionary();
    }

    private int GatheredBy(int skillId)
    {
        return _jobs.TryGetSkill(skillId, out var skill) ? skill.GatheredItemId : Skill.NoItem;
    }
}
