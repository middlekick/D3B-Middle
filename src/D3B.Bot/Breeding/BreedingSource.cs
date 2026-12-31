namespace D3B.Bot.Breeding;

/// <summary>How a mount lacking is obtained (D722).</summary>
public enum BreedingSource
{
    /// <summary>Caught with a net.</summary>
    Capture,

    /// <summary>Bought at the auction house.</summary>
    Purchase,

    /// <summary>Born of a pair.</summary>
    Birth,
}
