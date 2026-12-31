namespace D3B.Data.Mounts;

/// <summary>A gauge of a paddock, which a fuel fills and which moves something of every mount in it, by the client's identifier (D721).</summary>
public enum PaddockGauge
{
    /// <summary>The Baffeur, which lowers the serenity.</summary>
    Slapper = 1,

    /// <summary>The Caresseur, which raises the serenity.</summary>
    Patter = 2,

    /// <summary>The Foudroyeur, which raises the stamina.</summary>
    Blaster = 3,

    /// <summary>The Abreuvoir, which raises the maturity.</summary>
    Trough = 4,

    /// <summary>The Dragofesse, which raises the love.</summary>
    DragoButt = 5,

    /// <summary>The Mangeoire, which raises the experience.</summary>
    Feeder = 6,
}
