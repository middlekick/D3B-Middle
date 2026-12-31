using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>Something to do in a breeding (D724).</summary>
/// <param name="Kind">What.</param>
/// <param name="Mounts">The mounts it is done with.</param>
/// <param name="Paddock">The paddock, 0 when it is none or any.</param>
/// <param name="Gauges">The gauges to have active, the others not.</param>
/// <param name="ItemId">The mount to obtain, 0 for none.</param>
/// <param name="Count">How many of it.</param>
/// <param name="At">When it is worth doing, or <see langword="null"/> for now.</param>
public sealed record BreedingTask(BreedingTaskKind Kind, IReadOnlyList<OwnedMount> Mounts, int Paddock = 0, IReadOnlyList<PaddockGauge>? Gauges = null, int ItemId = 0, long Count = 0, DateTimeOffset? At = null);
