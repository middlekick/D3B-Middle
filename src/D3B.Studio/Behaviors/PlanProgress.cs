using System.Collections.Immutable;
using System.Text.Json;
using D3B.Bot.Characters;

namespace D3B.Studio.Behaviors;

/// <summary>Where a character is in a list of steps, kept so that the list is shown, and taken up again after a cut (D795).</summary>
/// <param name="Started">When the run began.</param>
/// <param name="Steps">Its steps, in the list's order.</param>
/// <param name="IsOver">Whether the list was played to its end.</param>
/// <param name="ResumeAt">The step the next run is to begin at, from 0, when the owner asked for it.</param>
public sealed record PlanProgress(DateTimeOffset Started, ImmutableArray<StepMark> Steps, bool IsOver, int? ResumeAt = null)
{
    private const string Prefix = "plan:";

    /// <summary>Gets the first step not ended, from 0; <see langword="null"/> when the list is over.</summary>
    public int? Next => !IsOver && Steps.ToList().FindIndex(step => step.Ended is null) is >= 0 and var next ? next : null;

    /// <summary>Tells whether a variable the characters keep is a list's place, no variable of the owner's.</summary>
    /// <param name="variable">The variable's name.</param>
    /// <returns>Whether it is.</returns>
    public static bool IsKept(string variable)
    {
        ArgumentNullException.ThrowIfNull(variable);

        return variable.StartsWith(Prefix, StringComparison.Ordinal);
    }

    /// <summary>Reads where a character is in a list.</summary>
    /// <param name="variables">What the characters keep.</param>
    /// <param name="character">The character.</param>
    /// <param name="list">The list's behavior id.</param>
    /// <returns>Its place, or <see langword="null"/> when it never played it.</returns>
    public static PlanProgress? Of(CharacterVariables variables, CharacterKey character, string list)
    {
        ArgumentNullException.ThrowIfNull(variables);

        try
        {
            return variables.Get(character, Prefix + list)?.Deserialize<PlanProgress>() is { Steps.IsDefault: false } progress ? progress : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Lists where every character is in every list it played.</summary>
    /// <param name="variables">What the characters keep.</param>
    /// <returns>The character, the list's behavior id and its place.</returns>
    public static IEnumerable<(CharacterKey Character, string List, PlanProgress Place)> All(CharacterVariables variables)
    {
        ArgumentNullException.ThrowIfNull(variables);

        return variables.All().Where(variable => IsKept(variable.Name)).Select(variable => (variable.Character, List: variable.Name[Prefix.Length..]))
            .Select(kept => (kept.Character, kept.List, Place: Of(variables, kept.Character, kept.List))).Where(kept => kept.Place is not null).Select(kept => (kept.Character, kept.List, kept.Place!));
    }

    /// <summary>Keeps it.</summary>
    /// <param name="variables">What the characters keep.</param>
    /// <param name="character">The character.</param>
    /// <param name="list">The list's behavior id.</param>
    public void Keep(CharacterVariables variables, CharacterKey character, string list)
    {
        ArgumentNullException.ThrowIfNull(variables);
        variables.Set(character, Prefix + list, JsonSerializer.SerializeToNode(this)!);
    }
}
