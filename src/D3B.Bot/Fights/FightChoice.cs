using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Characters;
using D3B.Engine.Tactics;
using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Fights;

/// <summary>What one character sets of the AI's conduct in its fights, the host's own standing for the rest (D805).</summary>
public sealed record FightChoice
{
    private const string Section = "Fights:Of";

    // Written for a list emptied on purpose: no value at all would be the host's again.
    private const string None = "none";

    /// <summary>Gets the choice of a character that sets nothing.</summary>
    public static FightChoice Inherited { get; } = new();

    /// <summary>Gets whether spectators may watch, or null for the host's.</summary>
    public bool? AllowsSpectators { get; init; }

    /// <summary>Gets whether it is ready as soon as placed, or null for the host's.</summary>
    public bool? ReadiesAtOnce { get; init; }

    /// <summary>Gets how it is placed, or null for the host's.</summary>
    public PlacementRule? Placement { get; init; }

    /// <summary>Gets the spells it never casts, in place of the host's, or null for the host's.</summary>
    public ImmutableSortedSet<int>? ExcludedSpells { get; init; }

    /// <summary>Reads every character's choice.</summary>
    /// <param name="configuration">The host's configuration.</param>
    /// <returns>The choices, by character.</returns>
    /// <exception cref="InvalidOperationException">A value does not read.</exception>
    public static ImmutableDictionary<CharacterKey, FightChoice> Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var choices = ImmutableDictionary.CreateBuilder<CharacterKey, FightChoice>();

        foreach (var account in configuration.GetSection(Section).GetChildren())
        {
            foreach (var character in account.GetChildren())
            {
                if (!CharacterKey.TryParseId($"{account.Key}:{character.Key}", out var key))
                    throw new InvalidOperationException($"{character.Path} names no character.");

                choices[key] = new FightChoice
                {
                    AllowsSpectators = character[nameof(AllowsSpectators)] is null ? null : FightConduct.ReadFlag(character, nameof(AllowsSpectators)),
                    ReadiesAtOnce = character[nameof(ReadiesAtOnce)] is null ? null : FightConduct.ReadFlag(character, nameof(ReadiesAtOnce)),
                    Placement = character[nameof(Placement)] is null ? null : FightConduct.ReadPlacement(character, nameof(Placement)),
                    ExcludedSpells = character[nameof(ExcludedSpells)] switch
                    {
                        null => null,
                        None => [],
                        _ => FightConduct.ReadSpells(character, nameof(ExcludedSpells)),
                    },
                };
            }
        }

        return choices.ToImmutable();
    }

    /// <summary>Gives the conduct the character follows.</summary>
    /// <param name="general">The host's.</param>
    /// <returns>The character's own where it sets one, else the host's.</returns>
    public FightConduct Over(FightConduct general)
    {
        ArgumentNullException.ThrowIfNull(general);

        return general with
        {
            AllowsSpectators = AllowsSpectators ?? general.AllowsSpectators,
            ReadiesAtOnce = ReadiesAtOnce ?? general.ReadiesAtOnce,
            Placement = Placement ?? general.Placement,
            ExcludedSpells = ExcludedSpells ?? general.ExcludedSpells,
        };
    }

    /// <summary>Gives the configuration that says it.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Each setting's key and value, null for what the host sets.</returns>
    public IReadOnlyDictionary<string, string?> ToConfiguration(CharacterKey character)
    {
        var own = $"{Section}:{character.ToId()}:";

        return new Dictionary<string, string?>
        {
            [own + nameof(AllowsSpectators)] = AllowsSpectators?.ToString(),
            [own + nameof(ReadiesAtOnce)] = ReadiesAtOnce?.ToString(),
            [own + nameof(Placement)] = Placement?.ToString(),
            [own + nameof(ExcludedSpells)] = ExcludedSpells is not { } spells ? null : spells.IsEmpty ? None : string.Join(',', spells.Select(id => id.ToString(CultureInfo.InvariantCulture))),
        };
    }
}
