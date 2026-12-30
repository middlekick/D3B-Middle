using System.Collections.Concurrent;
using D3B.Engine.Fights;

namespace D3B.Engine.Effects;

/// <summary>What a blow is to the buffs waiting for one (D692).</summary>
public static class Blows
{
    // A few hundred texts for the whole pack, each read once.
    private static readonly ConcurrentDictionary<string, BlowTriggers> _read = new(StringComparer.Ordinal);

    /// <summary>Reads the blows an effect waits for.</summary>
    /// <param name="triggers">The effect's triggers, as the pack writes them.</param>
    /// <returns>The blows named; none when it waits for something else, such as a turn's start.</returns>
    public static BlowTriggers Read(string triggers)
    {
        ArgumentNullException.ThrowIfNull(triggers);

        return _read.GetOrAdd(triggers, static text => text.Split('|').Aggregate(BlowTriggers.None, (all, one) => all | One(one)));
    }

    /// <summary>Gets what a blow is.</summary>
    /// <param name="caster">Who strikes.</param>
    /// <param name="target">Who is struck.</param>
    /// <param name="element">The blow's element.</param>
    /// <param name="melee">Whether the caster stands beside the target.</param>
    /// <param name="weapon">Whether a weapon strikes.</param>
    /// <returns>Every trigger the blow sets off.</returns>
    public static BlowTriggers Of(Combatant caster, Combatant target, EffectElement element, bool melee, bool weapon)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);

        return BlowTriggers.Any
            | (melee ? BlowTriggers.Melee : BlowTriggers.Distance)
            | (weapon ? BlowTriggers.Weapon : BlowTriggers.Spell)
            | (caster.Team == target.Team ? BlowTriggers.FromAlly : BlowTriggers.FromEnemy)
            | (caster.IsSummon ? BlowTriggers.FromSummon : BlowTriggers.None)
            | element switch
            {
                EffectElement.Neutral => BlowTriggers.Neutral,
                EffectElement.Earth => BlowTriggers.Earth,
                EffectElement.Fire => BlowTriggers.Fire,
                EffectElement.Water => BlowTriggers.Water,
                EffectElement.Air => BlowTriggers.Air,
                _ => BlowTriggers.None,
            };
    }

    private static BlowTriggers One(string trigger)
    {
        return trigger switch
        {
            "D" or "DV" => BlowTriggers.Any,
            "DM" => BlowTriggers.Melee,
            "DR" => BlowTriggers.Distance,
            "DCAC" => BlowTriggers.Weapon,
            "DS" => BlowTriggers.Spell,
            "DN" => BlowTriggers.Neutral,
            "DE" => BlowTriggers.Earth,
            "DF" => BlowTriggers.Fire,
            "DW" => BlowTriggers.Water,
            "DA" => BlowTriggers.Air,
            "DBE" => BlowTriggers.FromEnemy,
            "DBA" => BlowTriggers.FromAlly,
            "DI" => BlowTriggers.FromSummon,
            "PD" => BlowTriggers.Pushed,
            _ => BlowTriggers.None,
        };
    }
}
