namespace D3B.Storage.Backups;

/// <summary>What keeps a database from being opened, which a backup or another version of D3B solves (D732).</summary>
public enum DatabaseTrouble
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>SQLite finds it damaged.</summary>
    Damaged,

    /// <summary>A later version of D3B changed it, and this one would not know what it reads.</summary>
    Newer,
}
