using System.Collections.Immutable;
using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>What a paddock held when it was last read (D723).</summary>
/// <param name="At">When, or <see langword="null"/> when only the number of its mounts is known.</param>
/// <param name="Count">How many mounts it holds.</param>
/// <param name="Active">The gauges that act.</param>
public sealed record PaddockReading(DateTimeOffset? At, int Count, ImmutableList<PaddockGauge> Active);
