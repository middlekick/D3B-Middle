using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>A mount on the way to the one wanted (D722).</summary>
/// <param name="Mount">The mount.</param>
/// <param name="Source">How those lacking are obtained.</param>
/// <param name="Pair">The parents chosen, for one born.</param>
/// <param name="Uses">How many times it breeds, 0 for the mount wanted.</param>
/// <param name="Owned">How many of it are owned, those of no more use left out.</param>
/// <param name="Lacking">How many are still to be obtained.</param>
/// <param name="Matings">How many times its parents breed to give them, by its chance.</param>
public sealed record BreedingStep(Mount Mount, BreedingSource Source, MountPair? Pair, long Uses, int Owned, long Lacking, long Matings);
