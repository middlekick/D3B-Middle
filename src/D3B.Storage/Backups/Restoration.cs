namespace D3B.Storage.Backups;

/// <summary>What came of putting a backup back (D732).</summary>
/// <param name="Name">The backup's file.</param>
/// <param name="Failure">Why it could not be, everything left as it was; <see langword="null"/> when it was.</param>
public sealed record Restoration(string Name, string? Failure);
