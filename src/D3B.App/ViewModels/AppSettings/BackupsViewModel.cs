using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.Storage.Backups;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.AppSettings;

/// <summary>The backups in the settings' tab: made, listed and put back, even when the host does not start (D732).</summary>
internal sealed partial class BackupsViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly AppPreferences? _preferences;
    private readonly Toasts _toasts;
    private readonly Dialogs _dialogs;
    private readonly Restoration? _restoration;
    private BackupStore? _store;
    private bool _isHosts;
    private CultureInfo? _labelled;

    /// <summary>Gets the row the search reads.</summary>
    public SettingsRowViewModel Row { get; }

    /// <summary>Gets the row of the second folder.</summary>
    public SettingsRowViewModel SecondFolderRow { get; }

    /// <summary>Gets the backups, the latest first.</summary>
    public ObservableCollection<BackupViewModel> Items { get; } = [];

    /// <summary>Gets what the player must know: a database that does not open, settings that were lost, what a restoration did.</summary>
    public ObservableCollection<string> Notices { get; } = [];

    /// <summary>Gets when the last backup was made, or that none was.</summary>
    [ObservableProperty]
    public partial string LastLine { get; private set; } = "";

    /// <summary>Gets the line of the backup to be put back at the next start, or <see langword="null"/> when none is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAsked))]
    public partial string? AskedLine { get; private set; }

    /// <summary>Gets the second folder, or that there is none.</summary>
    [ObservableProperty]
    public partial string SecondFolder { get; private set; } = "";

    /// <summary>Gets whether a second folder was chosen.</summary>
    [ObservableProperty]
    public partial bool HasSecondFolder { get; private set; }

    /// <summary>Gets whether a backup is being made.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MakeCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Gets whether a backup waits for the next start.</summary>
    public bool IsAsked => AskedLine is not null;

    /// <summary>Gets whether there is a place to back up to.</summary>
    public bool IsAvailable => _store is not null;

    /// <summary>Gets or sets what opens a folder.</summary>
    public Action<string>? OpenFolder { get; set; }

    private bool CanMake => !IsBusy && _store is not null;

    /// <summary>Initializes a new instance of the <see cref="BackupsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="preferences">Where the second folder is remembered.</param>
    /// <param name="toasts">Where what was done is said.</param>
    /// <param name="dialogs">Where a restoration is confirmed.</param>
    /// <param name="store">The backups, until the host gives its own.</param>
    /// <param name="restoration">What came of the restoration asked for before this start.</param>
    public BackupsViewModel(Localizer localizer, AppPreferences? preferences, Toasts toasts, Dialogs dialogs, BackupStore? store = null, Restoration? restoration = null)
    {
        _localizer = localizer;
        _preferences = preferences;
        _toasts = toasts;
        _dialogs = dialogs;
        _store = store;
        _restoration = restoration;
        Row = new SettingsRowViewModel(localizer, "SettingBackups");
        SecondFolderRow = new SettingsRowViewModel(localizer, "SettingSecondFolder");
        Reload();
    }

    /// <summary>Takes the host's own store once it runs, and says the page again when the language changed.</summary>
    /// <param name="services">The host's services, if it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (!_isHosts && services?.GetService<BackupStore>() is { } hosts)
        {
            // A second folder chosen while the host got ready.
            if (_store is { } before)
                hosts.Places = hosts.Places with { SecondFolder = before.Places.SecondFolder };

            _store = hosts;
            _isHosts = true;
            OnPropertyChanged(nameof(IsAvailable));
            MakeCommand.NotifyCanExecuteChanged();
            Reload();
        }

        if (!_localizer.Culture.Equals(_labelled))
            Reload();
    }

    /// <summary>Reads the backups' folder again.</summary>
    public void Reload()
    {
        _labelled = _localizer.Culture;
        Items.Clear();
        Notices.Clear();

        if (_preferences is { Trouble: not PreferencesTrouble.None } preferences)
            Notices.Add(_localizer["PreferencesTrouble" + preferences.Trouble]);

        if (_restoration is { } restoration)
            Notices.Add(restoration.Failure is { } failure ? _localizer.Format("BackupNotRestored", restoration.Name, failure) : _localizer.Format("BackupRestored", restoration.Name));

        if (_store is not { } store)
            return;

        // The host checks it as it starts: one that runs opened it.
        if (!_isHosts && BackupStore.TroubleOf(store.Places.Database) is var trouble and not DatabaseTrouble.None)
            Notices.Add(_localizer["Database" + trouble]);

        if (store.Failure is { } reason)
            Notices.Add(_localizer.Format("BackupFailed", reason));

        foreach (var backup in store.List())
            Items.Add(new BackupViewModel(_localizer, backup));

        LastLine = Items is [var last, ..] ? _localizer.Format("BackupLast", last.When) : _localizer["BackupNone"];
        AskedLine = store.Asked is { } asked ? _localizer.Format("BackupAsked", Items.FirstOrDefault(item => Path.GetFileName(item.Backup.Path) == asked)?.When ?? asked) : null;
        HasSecondFolder = store.Places.SecondFolder is not null;
        SecondFolder = store.Places.SecondFolder ?? _localizer["BackupNoSecondFolder"];
    }

    /// <summary>Uses a second folder, which every backup from now on is copied to.</summary>
    /// <param name="folder">The folder, or <see langword="null"/> for none.</param>
    public void UseSecondFolder(string? folder)
    {
        if (_store is not { } store)
            return;

        if (folder is not null && Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).Equals(store.Places.Folder, StringComparison.OrdinalIgnoreCase))
        {
            _toasts.Show(new Toast(_localizer["BackupSameFolder"], Tone.Danger));

            return;
        }

        store.Places = store.Places with { SecondFolder = folder };
        _preferences?.RememberHost(new Dictionary<string, string?> { [BackupPlaces.SecondFolderKey] = folder });
        Reload();
    }

    [RelayCommand(CanExecute = nameof(CanMake))]
    private async Task MakeAsync()
    {
        if (_store is not { } store)
            return;

        IsBusy = true;

        try
        {
            var made = await Task.Run(() => store.Make(BackupKind.Manual));

            _toasts.Show(made is not null && store.Failure is null ? new Toast(_localizer["BackupMade"], Tone.Success) : new Toast(_localizer.Format("BackupFailed", store.Failure ?? ""), Tone.Danger));
        }
        finally
        {
            IsBusy = false;
        }

        Reload();
    }

    [RelayCommand]
    private void Restore(BackupViewModel item)
    {
        _dialogs.Ask(new QuestionViewModel(_dialogs, _localizer.Format("BackupRestoreTitle", item.When), _localizer["BackupRestoreMessage"], _localizer["BackupRestore"], _localizer["Cancel"], () => Ask(item), destructive: true));
    }

    [RelayCommand]
    private void Forget()
    {
        _store?.Forget();
        Reload();
    }

    [RelayCommand]
    private void NoSecondFolder()
    {
        UseSecondFolder(null);
    }

    [RelayCommand]
    private void Open()
    {
        if (_store is not { } store)
            return;

        Directory.CreateDirectory(store.Places.Folder);
        OpenFolder?.Invoke(store.Places.Folder);
    }

    private void Ask(BackupViewModel item)
    {
        try
        {
            _store?.Ask(item.Backup);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _toasts.Show(new Toast(_localizer.Format("BackupFailed", exception.Message), Tone.Danger));
        }

        Reload();
    }
}
