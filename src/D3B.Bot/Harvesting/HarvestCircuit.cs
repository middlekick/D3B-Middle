using System.Collections.Immutable;

namespace D3B.Bot.Harvesting;

/// <summary>A loop of maps to harvest, with what it should bring: reckoned, not measured (D707).</summary>
/// <param name="Maps">The maps, in the order they are gone through.</param>
/// <param name="Lap">How long a lap lasts, the harvests and the map changes.</param>
/// <param name="Changes">The map changes of a lap.</param>
/// <param name="KamasPerHour">What an hour brings at the average prices, the ways to the bank taken off.</param>
/// <param name="Items">How many of each resource an hour brings, by item.</param>
public sealed record HarvestCircuit(ImmutableArray<long> Maps, TimeSpan Lap, int Changes, double KamasPerHour, IReadOnlyDictionary<int, double> Items)
{
    /// <summary>Gets how many resources an hour brings.</summary>
    public double ItemsPerHour => Items.Values.Sum();

    /// <summary>Gets the same loop, bringing a share of what was reckoned, as the runs played say.</summary>
    /// <param name="share">The share.</param>
    /// <returns>The loop.</returns>
    public HarvestCircuit At(double share)
    {
        return this with { KamasPerHour = KamasPerHour * share, Items = Items.ToDictionary(pair => pair.Key, pair => pair.Value * share), BanksPerHour = BanksPerHour * share };
    }

    /// <summary>Gets the sub-areas the loop goes through, the one of most maps first.</summary>
    public ImmutableArray<int> SubAreas { get; init; } = [];

    /// <summary>Gets the map changes from the loop to the nearest bank, zaaps counted, or <see langword="null"/> when none is reached.</summary>
    public int? BankChanges { get; init; }

    /// <summary>Gets how many times an hour the bags are full, or <see langword="null"/> when what the character carries is not known.</summary>
    public double? BanksPerHour { get; init; }

    /// <summary>Gets the zaap nearest the loop and the map changes from it, or <see langword="null"/> when none is near.</summary>
    public (long MapId, int Changes)? Zaap { get; init; }
}
