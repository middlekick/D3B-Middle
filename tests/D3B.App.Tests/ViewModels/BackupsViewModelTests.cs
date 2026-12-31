using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.AppSettings;
using D3B.Data.Tests;
using D3B.Storage.Backups;
using Microsoft.Data.Sqlite;

namespace D3B.App.Tests.ViewModels;

[UiThread]
public sealed class BackupsViewModelTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly Toasts _toasts = new();
    private readonly Dialogs _dialogs = new();
    private readonly AppPreferences _preferences;
    private readonly BackupStore _store;

    public BackupsViewModelTests()
    {
        _preferences = AppPreferences.Load(_directory.Combine("app.json"));
        _store = new BackupStore(new BackupPlaces { Database = _directory.Combine("d3b.db"), Studio = _directory.Combine("studio"), Preferences = _preferences.Path }, TimeProvider.System);

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _store.Places.Database, Pooling = false }.ToString());

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = "CREATE TABLE Kept (Value TEXT)";
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private BackupsViewModel Backups(Restoration? restoration = null)
    {
        return new BackupsViewModel(new Localizer(Localizer.English), _preferences, _toasts, _dialogs, _store, restoration);
    }

    [Fact]
    public async Task ABackupIsMadeListedAndRestoredOnlyOnceConfirmed()
    {
        var backups = Backups();

        Assert.Equal("No backup yet", backups.LastLine);
        await backups.MakeCommand.ExecuteAsync(null);

        var item = Assert.Single(backups.Items);

        Assert.StartsWith("Asked for", item.Detail, StringComparison.Ordinal);
        backups.RestoreCommand.Execute(item);
        Assert.Null(_store.Asked);
        ((QuestionViewModel)_dialogs.Current!).ConfirmCommand.Execute(null);
        Assert.NotNull(_store.Asked);
        Assert.True(backups.IsAsked);
        backups.ForgetCommand.Execute(null);
        Assert.Null(_store.Asked);
        Assert.False(backups.IsAsked);
    }

    [Fact]
    public async Task TheSecondFolderIsRememberedAndUsedAtOnce()
    {
        var backups = Backups();
        var second = _directory.Combine("second");

        backups.UseSecondFolder(_store.Places.Folder);
        Assert.False(backups.HasSecondFolder);
        backups.UseSecondFolder(second);
        await backups.MakeCommand.ExecuteAsync(null);

        Assert.Single(Directory.EnumerateFiles(second));
        Assert.Equal(second, AppPreferences.Load(_preferences.Path).Host[BackupPlaces.SecondFolderKey]);
        backups.NoSecondFolderCommand.Execute(null);
        Assert.False(AppPreferences.Load(_preferences.Path).Host.ContainsKey(BackupPlaces.SecondFolderKey));
    }

    [Fact]
    public void WhatARestorationDidIsSaid()
    {
        Assert.Equal(["Backup a.zip is restored."], Backups(new Restoration("a.zip", null)).Notices);
        Assert.Contains("nothing was replaced: Locked.", Assert.Single(Backups(new Restoration("a.zip", "Locked.")).Notices), StringComparison.Ordinal);
    }
}
