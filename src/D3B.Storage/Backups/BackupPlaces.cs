using D3B.Studio.Assets;
using Microsoft.Extensions.Configuration;

namespace D3B.Storage.Backups;

/// <summary>What a backup takes and puts back, and where the backups are (D732).</summary>
/// <remarks>
/// These places and no other: a capture of the game holds the account's login ticket, and never goes in an archive one may hand on.
/// </remarks>
public sealed record BackupPlaces
{
    /// <summary>The setting naming the app's own settings' file, which the app gives.</summary>
    public const string PreferencesKey = "Backups:Preferences";

    /// <summary>The setting naming a second folder every backup is copied to, none by default.</summary>
    public const string SecondFolderKey = "Backups:SecondFolder";

    /// <summary>The backups' folder, beside the database.</summary>
    public const string FolderName = "backups";

    /// <summary>Gets the database's file.</summary>
    public required string Database { get; init; }

    /// <summary>Gets the project's folder.</summary>
    public required string Studio { get; init; }

    /// <summary>Gets the app's own settings, if an app runs the host.</summary>
    public string? Preferences { get; init; }

    /// <summary>Gets the second folder, if one was chosen.</summary>
    public string? SecondFolder { get; init; }

    /// <summary>Gets the folder of the prices others gave, beside the database.</summary>
    public string Shared => Path.Combine(Path.GetDirectoryName(Database)!, Prices.ShareFolder.Name);

    /// <summary>Gets the backups' folder.</summary>
    public string Folder => Path.Combine(Path.GetDirectoryName(Database)!, FolderName);

    /// <summary>Reads the places from the host's configuration.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The places.</returns>
    public static BackupPlaces Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new BackupPlaces
        {
            Database = Path.GetFullPath(configuration[StorageSettings.PathKey] ?? StorageSettings.DefaultPath),
            Studio = Path.GetFullPath(configuration[StudioSettings.PathKey] ?? StudioSettings.DefaultPath),
            Preferences = configuration[PreferencesKey] is { Length: > 0 } preferences ? Path.GetFullPath(preferences) : null,
            SecondFolder = configuration[SecondFolderKey] is { Length: > 0 } second ? Path.GetFullPath(second) : null,
        };
    }
}
