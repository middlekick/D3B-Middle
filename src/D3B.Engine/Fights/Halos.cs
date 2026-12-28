using System.Collections.Immutable;
using D3B.Engine.Criteria;
using D3B.Engine.Maps;

namespace D3B.Engine.Fights;

/// <summary>A caster's halos, such as a Bellaphone's Bellaura: who bears one, how far it reaches and who stands in it.</summary>
/// <remarks>
/// <para>
/// Read from the pack of 3.8.4.9: effect 403 gives a fighter a halo by its id, 404 disables one, and counter 33276 holds its
/// size, 1 to 4, which 4071 and 4072 change and 4073 sets back to 2. A target mask asks of them by <c>ICH</c>, <c>HCH</c> and
/// <c>Ct</c> (<see cref="TargetMask"/>).
/// </para>
/// <para>
/// Measured on the game captures of 28 December 2026: of 561 casts asking whether their target stood in the halo, on the
/// caster or detached onto another fighter, the server answered every one as a distance to the bearer of at most the size
/// does. The server never sends the counter's changes, its buff keeping the value 2 given at the fight's start: it tells the
/// size by the states of the least and the greatest one, so those two are named here.
/// </para>
/// </remarks>
internal static class Halos
{
    /// <summary>The effect giving a fighter a halo, its id the buff's value.</summary>
    public const int Given = 403;

    /// <summary>The effect disabling a halo of the fighter's.</summary>
    public const int Disabled = 404;

    /// <summary>The effect starting a counter, its first value the buff's.</summary>
    public const int Counter = 4070;

    /// <summary>The spell counting the halo's size, by whose id masks and effects name the counter.</summary>
    public const int Size = 33276;

    private const int Smallest = 7289;
    private const int Greatest = 7290;
    private const int UsualSize = 2;
    private const int LargeSize = 3;
    private const int MaxSize = 4;

    /// <summary>Gets the size of a fighter's halo.</summary>
    /// <param name="caster">The fighter whose halo it is.</param>
    /// <returns>The size, in cells; null for a fighter that has no such counter.</returns>
    public static int? SizeOf(Combatant caster)
    {
        foreach (var held in caster.Buffs)
        {
            if (held.EffectId is not Counter || held.SpellId is not Size)
                continue;

            if (caster.HasState(Smallest))
                return 1;

            return caster.HasState(Greatest) ? Math.Max(LargeSize, held.Value) : UsualSize;
        }

        return null;
    }

    /// <summary>Gets a fighter once its halo's size changed, the states the server tells it by with it.</summary>
    /// <param name="caster">The fighter whose halo it is.</param>
    /// <param name="change">The cells added, or taken when negative; null to set the size back.</param>
    /// <returns>The fighter; the same when it has no halo's counter.</returns>
    public static Combatant Resized(Combatant caster, int? change)
    {
        if (SizeOf(caster) is not { } was)
            return caster;

        var size = change is { } cells ? Math.Clamp(was + cells, 1, MaxSize) : UsualSize;
        var states = caster.States.Remove(Smallest).Remove(Greatest);

        if (size is 1)
            states = states.Add(Smallest);
        else if (size >= LargeSize)
            states = states.Add(Greatest);

        return caster with
        {
            States = states,
            Buffs = [.. caster.Buffs.Select(held => held.EffectId is Counter && held.SpellId is Size ? held with { Value = size } : held)],
        };
    }

    /// <summary>Tells whether a fighter bears a caster's halo, enabled.</summary>
    /// <param name="bearer">The fighter.</param>
    /// <param name="casterId">The caster whose halo it is.</param>
    /// <param name="halos">The halos' ids, any of which will do.</param>
    /// <returns>Whether it bears one.</returns>
    public static bool Bears(Combatant bearer, long casterId, ImmutableArray<int> halos)
    {
        foreach (var held in bearer.Buffs)
        {
            if (held.EffectId is Given && held.CasterId == casterId && halos.Contains(held.Value) && !IsDisabled(bearer, held.Value))
                return true;
        }

        return false;
    }

    /// <summary>Tells whether a fighter stands in a caster's halo, whoever bears it.</summary>
    /// <param name="caster">The caster whose halo it is.</param>
    /// <param name="target">The fighter.</param>
    /// <param name="fighters">Every fighter of the fight.</param>
    /// <param name="halos">The halos' ids, any of which will do.</param>
    /// <returns>Whether it stands in one; unknown when no cell tells it, or no size.</returns>
    public static CriterionAnswer Covers(Combatant caster, Combatant target, IReadOnlyCollection<Combatant> fighters, ImmutableArray<int> halos)
    {
        var answer = CriterionAnswer.False;

        foreach (var bearer in fighters)
        {
            if (!bearer.IsAlive || !Bears(bearer, caster.Id, halos))
                continue;

            if (bearer.Cell is Combatant.NoCell || target.Cell is Combatant.NoCell || SizeOf(caster) is not { } size)
                answer = CriterionAnswer.Unknown;
            else if (MapGeometry.Distance(bearer.Cell, target.Cell) <= size)
                return CriterionAnswer.True;
        }

        return answer;
    }

    private static bool IsDisabled(Combatant bearer, int halo)
    {
        foreach (var held in bearer.Buffs)
        {
            if (held.EffectId is Disabled && held.Value == halo)
                return true;
        }

        return false;
    }
}
