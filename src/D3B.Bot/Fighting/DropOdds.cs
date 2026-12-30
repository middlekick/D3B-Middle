using D3B.Bot.Characters;

namespace D3B.Bot.Fighting;

/// <summary>What a monster beaten gives of an item, from its drop's chance and the character's prospecting (D700).</summary>
/// <remarks>
/// <para>
/// Measured on 3,883 fights the owner's characters won alone on 3.8.4.9, 27,000 drops of known monsters and grades: a monster
/// gives one object of a drop at most, whatever its odds (15,570 objects for 15,586 expected), and the odds are the
/// chance times 1.27 at 165 of prospecting (1.26 to 1.28 at two units of likelihood), 1.10 at 106 (1.06 to 1.13), not times 1.65
/// and 1.06 as the prospecting over 100 has it. The line through the two stands for the others.
/// </para>
/// <para>
/// A challenge won for the drops and the bonus the fight's end names multiply the odds too, each by itself, as measured there;
/// neither is known before the fight, so that what is reckoned here is the least to expect.
/// </para>
/// </remarks>
public static class DropOdds
{
    /// <summary>The prospecting among a character's characteristics.</summary>
    public const int Prospecting = 48;

    /// <summary>How many monsters the group reckoned with holds.</summary>
    public const int GroupSize = 4;

    // ponytail: a line through two prospectings measured; measure a third, over 200, before trusting it there.
    private const double AtNone = 0.8;
    private const double PerPoint = 0.00285;

    /// <summary>Gets the prospecting the odds count for a character.</summary>
    /// <param name="state">The character.</param>
    /// <returns>Its prospecting; 0 while it is not known.</returns>
    public static int ProspectingOf(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.Characteristics.GetValueOrDefault(Prospecting);
    }

    /// <summary>Gets how many objects of a drop a monster beaten gives on average.</summary>
    /// <param name="chance">The drop's chance, in percent.</param>
    /// <param name="prospecting">The character's prospecting; 0 when not known, which leaves the chance as it is.</param>
    /// <returns>From 0 to 1.</returns>
    public static double Of(double chance, int prospecting)
    {
        return Math.Clamp(chance / 100 * (prospecting <= 0 ? 1 : AtNone + (PerPoint * prospecting)), 0, 1);
    }
}
