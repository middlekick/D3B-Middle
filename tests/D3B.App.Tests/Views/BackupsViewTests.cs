using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.AppSettings;
using D3B.App.Views;
using D3B.Bot.Hosting;
using D3B.Data.Tests;
using D3B.Storage.Backups;
using Microsoft.Data.Sqlite;

namespace D3B.App.Tests.Views;

public sealed class BackupsViewTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly BackupStore _store;

    public BackupsViewTests()
    {
        _store = new BackupStore(new BackupPlaces { Database = _directory.Combine("d3b.db"), Studio = _directory.Combine("studio"), Preferences = _directory.Combine("app.json") }, TimeProvider.System);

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

    [Fact]
    public async Task TheSettingsHoldAndWithADatabaseThatDoesNotOpenTheBackupsShowAtEachSizeAndInEachLanguage()
    {
        _store.Make(BackupKind.Manual);
        await File.WriteAllTextAsync(_store.Places.Database, "This is no database, and SQLite says so when it reads it.", TestContext.Current.CancellationToken);

        // The host never gets ready, as when the database stops it.
        var runner = new HostRunner(_ => new TaskCompletionSource<BotHostStart>().Task);

        var (cut, notices, buttons) = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(BackupsViewTests).Assembly).Dispatch(
            () =>
            {
                var localizer = Localizer.Instance;
                var cut = new List<string>();
                var notices = new List<string>();
                var main = new MainViewModel(runner, localizer, AppPreferences.Load(_directory.Combine("app.json")), backups: _store);
                var window = new MainWindow { DataContext = main };

                main.ShowSettingsCommand.Execute(null);
                window.Show();

                foreach (var culture in new[] { Localizer.English, Localizer.French, Localizer.Spanish })
                {
                    localizer.Use(culture);
                    main.Refresh();
                    main.Settings.Show(SettingsSection.Files);
                    Dispatcher.UIThread.RunJobs();
                    notices.AddRange(main.Settings.Backups.Notices);

                    var page = window.GetVisualDescendants().OfType<BackupsView>().Single();

                    page.BringIntoView();

                    foreach (var section in new[] { SettingsSection.General, SettingsSection.Bots, SettingsSection.Advanced, SettingsSection.Files })
                    {
                        main.Settings.Show(section);
                        cut.AddRange(Layouts.Cut(window, window.GetVisualDescendants().OfType<SettingsView>().Single(), $"settings-{section.ToString().ToLowerInvariant()}-{culture.TwoLetterISOLanguageName}"));
                    }

                    page.GetVisualDescendants().OfType<Button>().Last().BringIntoView();
                    Dispatcher.UIThread.RunJobs();
                    Drawings.Draw(window, "backups-list-" + culture.TwoLetterISOLanguageName);
                }

                var buttons = window.GetVisualDescendants().OfType<BackupsView>().Single().GetVisualDescendants().OfType<Button>().Count(button => button.IsEffectivelyVisible && button.Classes.Contains("Ghost"));

                localizer.Use(Localizer.English);
                window.Close();

                return (cut, notices, buttons);
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(cut);
        Assert.Equal(3, notices.Count);
        Assert.Contains(notices, notice => notice.Contains("abîmée", StringComparison.Ordinal));
        Assert.Equal(1, buttons);
    }
}
