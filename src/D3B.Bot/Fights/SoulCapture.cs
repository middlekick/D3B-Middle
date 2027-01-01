using System.Collections.Frozen;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Inventory;
using D3B.Bot.Runtime;
using D3B.Data.Monsters;

namespace D3B.Bot.Fights;

/// <summary>The archmonsters' and dungeon bosses' souls a character captures, by the soul stone it wears and the spell it casts (D565).</summary>
/// <remarks>
/// Measured in the client 3.7.14.18 (D533): spell 413 "Capture d'âmes", 4 AP on the caster itself, every 3 rounds, castable
/// only while a soul stone is worn, puts the caster in a state that captures the souls of the creatures vanquished as the
/// fight ends; since 3.5, only archmonsters' and bosses' souls. The stone worn must capture the group's highest level.
/// </remarks>
public static class SoulCapture
{
    /// <summary>The spell that captures souls, "Capture d'âmes".</summary>
    public const int SpellId = 413;

    /// <summary>Gets the crafted soul stones, items of type 83, by item: the highest level each captures.</summary>
    /// <remarks>Measured in the client 3.7.14.18 (D533): effect 705 of each, the largest capturing every level.</remarks>
    public static FrozenDictionary<int, int> Stones { get; } = new Dictionary<int, int>
    {
        [9_686] = 50,
        [9_687] = 100,
        [9_688] = 150,
        [9_689] = 190,
        [9_690] = int.MaxValue,
    }.ToFrozenDictionary();

    /// <summary>Lists the empty soul stones a character carries (D777).</summary>
    /// <param name="state">Its state.</param>
    /// <returns>Each kind, the smallest first.</returns>
    public static IEnumerable<Supply> SuppliesOf(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.Inventory.Values.Where(stack => Stones.ContainsKey(stack.ItemId))
            .GroupBy(stack => stack.ItemId)
            .OrderBy(kind => Stones[kind.Key])
            .Select(kind => new Supply(kind.Key, kind.Sum(stack => (long)stack.Quantity)));
    }

    /// <summary>Gets the smallest stone carried, or worn in the fight consumable slot, that captures a level.</summary>
    /// <param name="inventory">The character's stacks.</param>
    /// <param name="level">The group's highest level.</param>
    /// <returns>The stack of the stone, the one worn on a tie; null when none captures the level.</returns>
    public static InventoryItem? StoneFor(IEnumerable<InventoryItem> inventory, int level)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        // The owner's choice (D565): the smallest that suffices, so that the large stones are kept for the high levels.
        return inventory
            .Where(stack => stack.Quantity > 0 && stack.Position is InventoryItem.NotWorn or InventoryItem.FightConsumable && Stones.TryGetValue(stack.ItemId, out var most) && most >= level)
            .OrderBy(stack => Stones[stack.ItemId])
            .ThenByDescending(stack => stack.Position is InventoryItem.FightConsumable)
            .FirstOrDefault();
    }

    /// <summary>Gets the level a group's soul capture needs: its highest monster's, when it holds an archmonster or a dungeon's boss.</summary>
    /// <param name="group">The group on the map.</param>
    /// <param name="monsters">The pack's monsters, whose flags each has.</param>
    /// <returns>The level, or null when the group holds neither.</returns>
    public static int? LevelToCapture(MapMonsterGroup group, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(monsters);

        return HoldsSoul(group, monsters) ? group.Monsters.Max(member => member.Level) : null;
    }

    /// <summary>Gets whether a group on the map holds an archmonster or a dungeon's boss.</summary>
    /// <param name="group">The group on the map.</param>
    /// <param name="monsters">The pack's monsters, whose flags each has.</param>
    /// <returns>Whether it does.</returns>
    public static bool HoldsSoul(MapMonsterGroup group, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(monsters);

        return group.Monsters.Any(member => HasSoul(member.MonsterId, monsters));
    }

    /// <summary>Gets whether a group on the map holds an archmonster a stone the character carries captures: what a run capturing souls stops for on its way, whatever it hunts (D711).</summary>
    /// <param name="group">The group on the map.</param>
    /// <param name="inventory">The character's stacks.</param>
    /// <param name="monsters">The pack's monsters, whose flags each has.</param>
    /// <returns>Whether it does.</returns>
    public static bool IsWorthStopping(MapMonsterGroup group, IEnumerable<InventoryItem> inventory, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(monsters);

        return group.Monsters.Any(member => monsters.TryGetMonster(member.MonsterId, out var monster) && (monster.Properties & MonsterProperties.IsMiniBoss) is not 0)
            && StoneFor(inventory, group.Monsters.Max(member => member.Level)) is not null;
    }

    /// <summary>Gets whether an archmonster is among a fight's enemies, alive or dead: the souls of those vanquished are captured as it ends.</summary>
    /// <param name="fight">The fight, as the bot knows it.</param>
    /// <param name="monsters">The pack's monsters, whose flags each has.</param>
    /// <returns>Whether one is.</returns>
    public static bool HoldsSoul(FightState fight, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(monsters);

        return fight.Fighters.Values.Any(fighter => fighter.Team != fight.Team && fighter.MonsterId is { } id && HasSoul(id, monsters));
    }

    /// <summary>Wears, in the fight consumable slot, the smallest stone carried that captures a group's souls (D565).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="group">The group about to be attacked.</param>
    /// <param name="monsters">The pack's monsters, whose flags each has.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Whether the group holds nothing to capture, or a stone that suffices is worn.</returns>
    public static async Task<bool> WearSoulStoneAsync(this BotContext context, MapMonsterGroup group, MonsterCatalog monsters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (LevelToCapture(group, monsters) is not { } level)
            return true;

        var self = context.State.Key.CharacterId;

        if (StoneFor(context.State.Inventory.Values, level) is not { } stone)
        {
            FightLog.NoStoneToWear(context.Log, self, level);

            return false;
        }

        if (stone.Position is InventoryItem.FightConsumable)
            return true;

        var outcome = await context.WearObjectAsync(stone.Uid, InventoryItem.FightConsumable, cancellationToken).ConfigureAwait(false);

        if (outcome is ObjectWearOutcome.Worn)
            FightLog.WoreForCapture(context.Log, self, stone.ItemId);
        else
            FightLog.NotWornForCapture(context.Log, self, stone.ItemId, outcome);

        return outcome is ObjectWearOutcome.Worn;
    }

    private static bool HasSoul(int monsterId, MonsterCatalog monsters)
    {
        return monsters.TryGetMonster(monsterId, out var monster) && (monster.Properties & (MonsterProperties.IsMiniBoss | MonsterProperties.IsBoss)) is not 0;
    }
}
