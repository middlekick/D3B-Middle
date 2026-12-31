namespace D3B.Storage.Backups;

/// <summary>Why a backup was made, which says how long it is kept (D732).</summary>
public enum BackupKind
{
    /// <summary>The day's: the last seven, then the last of each of four weeks.</summary>
    Daily,

    /// <summary>Before a new version changes the database: the last three.</summary>
    Version,

    /// <summary>Asked for by the player: kept until the player deletes it.</summary>
    Manual,

    /// <summary>What a restoration replaced: the last three.</summary>
    Replaced,
}
