namespace D3B.Bot.Harvesting;

/// <summary>What the search of a loop found (D707).</summary>
/// <param name="Best">The loop that brings the most, or <see langword="null"/> when there is none.</param>
/// <param name="Former">What the harvest did until then: the automatic place's sub-area, gone through to the nearest map each time; <see langword="null"/> when it finds none.</param>
/// <param name="TooHigh">The resources asked for above the level of the character's profession, left out.</param>
/// <param name="Unplaced">The resources asked for no map is known to give, no bot having come across their picture yet.</param>
/// <param name="Unpriced">The resources asked for without an average price, which count for no kamas.</param>
public sealed record HarvestCircuitPlan(HarvestCircuit? Best, HarvestCircuit? Former, IReadOnlyList<int> TooHigh, IReadOnlyList<int> Unplaced, IReadOnlyList<int> Unpriced);
