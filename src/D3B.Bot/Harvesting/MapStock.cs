using System.Collections.Frozen;

namespace D3B.Bot.Harvesting;

/// <summary>What a map gives to gather, as far as the host knows (D653).</summary>
/// <param name="Resources">How many of its elements give each resource, by item.</param>
/// <param name="Unknown">How many of its elements the host cannot tell yet, a door or a resource.</param>
/// <param name="IsSeen">Whether a bot was on the map and the server listed its elements, rather than foretold from their graphics.</param>
public sealed record MapStock(FrozenDictionary<int, int> Resources, int Unknown, bool IsSeen)
{
    /// <summary>A map that gives nothing the host knows of.</summary>
    public static MapStock Empty { get; } = new(FrozenDictionary<int, int>.Empty, 0, false);

    /// <summary>Counts the elements that give one of some resources.</summary>
    /// <param name="resources">The resources, by item; every one when empty.</param>
    /// <returns>How many.</returns>
    public int CountOf(IReadOnlySet<int> resources)
    {
        ArgumentNullException.ThrowIfNull(resources);

        return Resources.Where(pair => resources.Count is 0 || resources.Contains(pair.Key)).Sum(pair => pair.Value);
    }
}
