namespace D3B.Storage.Backups;

/// <summary>A backup kept: an archive holding the database, the project's assets, the app's settings and the prices others gave (D732).</summary>
/// <param name="Path">The archive.</param>
/// <param name="Kind">Why it was made.</param>
/// <param name="At">When, to the second.</param>
/// <param name="Bytes">Its size.</param>
public sealed record Backup(string Path, BackupKind Kind, DateTimeOffset At, long Bytes);
