namespace D3B.Storage.Breeding;

/// <summary>An account's mounts, as the database keeps them (D723).</summary>
public sealed class KeptStable
{
    /// <summary>Gets the account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets or sets the mounts and the paddocks, as JSON.</summary>
    public string Mounts { get; set; } = "{}";
}
