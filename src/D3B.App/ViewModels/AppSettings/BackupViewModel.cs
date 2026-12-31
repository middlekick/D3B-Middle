using D3B.App.Localization;
using D3B.Storage.Backups;

namespace D3B.App.ViewModels.AppSettings;

/// <summary>A backup in the settings' list (D732).</summary>
internal sealed class BackupViewModel
{
    /// <summary>Gets the backup.</summary>
    public Backup Backup { get; }

    /// <summary>Gets when it was made, in the player's time.</summary>
    public string When { get; }

    /// <summary>Gets why it was made, and its size.</summary>
    public string Detail { get; }

    /// <summary>Initializes a new instance of the <see cref="BackupViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="backup">The backup.</param>
    public BackupViewModel(Localizer localizer, Backup backup)
    {
        Backup = backup;
        When = backup.At.LocalDateTime.ToString("f", localizer.Culture);
        Detail = localizer.Format("BackupLine", localizer["BackupKind" + backup.Kind], (backup.Bytes / 1048576d).ToString("0.0", localizer.Culture));
    }
}
