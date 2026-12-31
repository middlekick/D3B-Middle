using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>What it takes to have a mount: an estimate (D722).</summary>
/// <param name="Steps">The mounts on the way, the first generation first, the one wanted last.</param>
/// <param name="Loads">How many times a paddock is filled.</param>
/// <param name="Duration">How long the paddocks work.</param>
/// <param name="Fuels">The cheapest fuel of each gauge used, and how many of it.</param>
/// <param name="FuelCost">What they cost.</param>
/// <param name="NetCost">What the nets cost, one a mount caught.</param>
/// <param name="MountCost">What the mounts bought cost.</param>
/// <param name="Unpriced">How many items have no price known: the cost leaves them out.</param>
public sealed record BreedingPlan(IReadOnlyList<BreedingStep> Steps, long Loads, TimeSpan Duration, IReadOnlyList<(PaddockFuel Fuel, long Count)> Fuels, long FuelCost, long NetCost, long MountCost, int Unpriced)
{
    /// <summary>Gets what everything costs, in kamas.</summary>
    public long Cost => FuelCost + NetCost + MountCost;

    /// <summary>Gets how many mounts are caught.</summary>
    public long Captures => Steps.Where(step => step.Source is BreedingSource.Capture).Sum(step => step.Lacking);

    /// <summary>Gets how many times two mounts breed.</summary>
    public long Matings => Steps.Sum(step => step.Matings);

    /// <summary>Gets whether nothing is left to do.</summary>
    public bool IsDone => Steps.All(step => step.Lacking is 0);
}
