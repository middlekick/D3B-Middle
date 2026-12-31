namespace D3B.Bot.Breeding;

/// <summary>What a breeding's plan counts on (D722).</summary>
public sealed record BreedingOptions
{
    /// <summary>The least chance a plan is made with: below, the numbers mean nothing.</summary>
    public const int LeastChance = 10;

    /// <summary>Gets how often two parents give the mount wanted, in percent.</summary>
    /// <remarks>The client's data do not say it: the game shows it before two mounts breed.</remarks>
    public int Chance { get; init; } = 30;

    /// <summary>Gets how many paddocks are used.</summary>
    public int Paddocks { get; init; } = 1;

    /// <summary>Gets how full the paddocks' gauges are kept, an index of the catalog's tiers: the fuller, the faster and the dearer to start.</summary>
    public int Tier { get; init; }

    /// <summary>Gets whether two mounts that bred are made into one that breeds again.</summary>
    public bool Clones { get; init; } = true;

    /// <summary>Gets whether a mount cheaper to buy than to breed or to catch is bought.</summary>
    public bool Buys { get; init; }
}
