using D3B.App.Localization;
using D3B.Bot.Banks;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.Texts;
using D3B.Data.World;

namespace D3B.App.ViewModels.Prices;

/// <summary>Says where the items come from, in the player's language (D655, D685).</summary>
internal sealed class ItemOrigins
{
    private readonly Localizer _localizer;
    private readonly GameTables _tables;
    private readonly GameTexts? _texts;
    private readonly GameWorld? _world;
    private readonly FarmEstimator? _estimator;
    private readonly Dictionary<int, Skill> _gathering;

    /// <summary>Initializes a new instance of the <see cref="ItemOrigins"/> class.</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="tables">The game's tables.</param>
    /// <param name="texts">The game's texts, when the pack holds them.</param>
    /// <param name="world">The world, when the pack holds it.</param>
    /// <param name="estimator">What knows which monster drops an item, when the pack holds the maps.</param>
    public ItemOrigins(Localizer localizer, GameTables tables, GameTexts? texts, GameWorld? world, FarmEstimator? estimator)
    {
        _localizer = localizer;
        _tables = tables;
        _texts = texts;
        _world = world;
        _estimator = estimator;
        _gathering = tables.Jobs.Skills.ToArray().Where(skill => skill.GatheredItemId != Skill.NoItem).GroupBy(skill => skill.GatheredItemId).ToDictionary(group => group.Key, group => group.MinBy(skill => skill.MinLevel));
    }

    /// <summary>Finds where an item comes from: gathered, then crafted for an equipment, dropped, then crafted.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its source and what to say of it, empty when nothing is known.</returns>
    public (ItemSource Source, string Text) Of(int itemId)
    {
        if (_gathering.TryGetValue(itemId, out var skill) && _tables.Jobs.TryGetJob(skill.JobId, out var gatherer))
            return (ItemSource.Gathered, _localizer.Format("PricesGathered", Name(gatherer.NameId, gatherer.Id), skill.MinLevel));

        var crafted = _tables.Recipes.LinesOf(itemId) is [var line, ..] && _tables.Jobs.TryGetJob(line.JobId, out var job) && _tables.Items.TryGetItem(itemId, out var item)
            ? _localizer.Format("PricesCrafted", Name(job.NameId, job.Id), item.Level)
            : null;

        if (crafted is not null && _tables.Items.IsEquipment(itemId))
            return (ItemSource.Crafted, crafted);

        if (DropOf(_estimator?.BestDropOf(itemId)) is { } drop)
            return (ItemSource.Dropped, drop.Text);

        return crafted is null ? (ItemSource.Other, "") : (ItemSource.Crafted, crafted);
    }

    /// <summary>Finds the monster that drops an item the most often to a character of a level.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="level">The character's level.</param>
    /// <returns>Its chance in percent and what to say of it, or <see langword="null"/> when no usual monster drops it.</returns>
    public (double Chance, string Text)? DropOf(int itemId, int level)
    {
        return DropOf(_estimator?.BestDropOf(itemId, level));
    }

    /// <summary>Reads a name of the game.</summary>
    /// <param name="nameId">The text.</param>
    /// <param name="id">What it names, said instead of a text the pack lacks.</param>
    /// <returns>The name.</returns>
    public string Name(int nameId, int id)
    {
        return _texts is not null && _texts.TryGet(_localizer.GameLanguage, nameId, out var name) ? name : $"#{id}";
    }

    /// <summary>Reads an item's name.</summary>
    /// <param name="id">The item.</param>
    /// <returns>Its name.</returns>
    public string ItemName(int id)
    {
        return _tables.Items.TryGetItem(id, out var item) ? Name(item.NameId, id) : $"#{id}";
    }

    /// <summary>Reads a sub-area's name.</summary>
    /// <param name="id">The sub-area.</param>
    /// <returns>Its name.</returns>
    public string SubAreaName(int id)
    {
        return _world is not null && _world.Atlas.TryGetSubArea(id, out var subArea) ? Name(subArea.NameId, id) : $"#{id}";
    }

    private (double Chance, string Text)? DropOf((int MonsterId, int SubAreaId, double Chance)? found)
    {
        return found is { } drop && _tables.Monsters.TryGetMonster(drop.MonsterId, out var monster)
            ? (drop.Chance, _localizer.Format("PricesDropped", Name(monster.NameId, monster.Id), drop.Chance.ToString("0.##", _localizer.Culture), SubAreaName(drop.SubAreaId)))
            : null;
    }
}
