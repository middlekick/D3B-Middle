namespace D3B.Bot.Breeding;

/// <summary>What to do next in a breeding (D724).</summary>
public enum BreedingTaskKind
{
    /// <summary>Open the stable and the paddocks, whose mounts D3B never read.</summary>
    Read,

    /// <summary>Have two mounts breed.</summary>
    Mate,

    /// <summary>Make two mounts that bred into one that breeds again.</summary>
    Clone,

    /// <summary>Put mounts that are items in the stable.</summary>
    Unpack,

    /// <summary>Put mounts in a paddock.</summary>
    Place,

    /// <summary>Set a paddock's gauges.</summary>
    Set,

    /// <summary>Wait for a paddock's gauges.</summary>
    Wait,

    /// <summary>Catch wild mounts.</summary>
    Capture,

    /// <summary>Buy mounts.</summary>
    Purchase,
}
