using System.IO.Compression;
using D3B.Bot.Hosting;
using D3B.Data.Tests;
using D3B.Storage.Backups;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Storage.Tests.Backups;

public sealed class BackupStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));
    private readonly BackupPlaces _places;
    private readonly BackupStore _store;

    public BackupStoreTests()
    {
        _places = new BackupPlaces
        {
            Database = _directory.Combine("data", "d3b.db"),
            Studio = _directory.Combine("app", "studio"),
            Preferences = _directory.Combine("app", "app.json"),
        };
        _store = new BackupStore(_places, _time);
        Directory.CreateDirectory(Path.GetDirectoryName(_places.Database)!);
        Directory.CreateDirectory(Path.Combine(_places.Studio, "profiles"));
        Directory.CreateDirectory(_places.Shared);
        Execute("CREATE TABLE Kept (Value TEXT); INSERT INTO Kept VALUES ('before')");
        File.WriteAllText(Path.Combine(_places.Studio, "profiles", "farm.json"), "before");
        File.WriteAllText(Path.Combine(_places.Shared, "friend.json"), "before");
        File.WriteAllText(_places.Preferences, "before");
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection(new StorageSettings { Path = _places.Database }.ConnectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private string Value()
    {
        using var connection = new SqliteConnection(new StorageSettings { Path = _places.Database }.ConnectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = "SELECT Value FROM Kept";

        return (string)command.ExecuteScalar()!;
    }

    private string[] Everything()
    {
        var profile = Path.Combine(_places.Studio, "profiles", "farm.json");

        return [Value(), File.Exists(profile) ? File.ReadAllText(profile) : "", File.ReadAllText(Path.Combine(_places.Shared, "friend.json")), File.ReadAllText(_places.Preferences!)];
    }

    private void Change()
    {
        Execute("UPDATE Kept SET Value = 'after'");
        File.WriteAllText(Path.Combine(_places.Studio, "profiles", "farm.json"), "after");
        File.WriteAllText(Path.Combine(_places.Studio, "profiles", "new.json"), "after");
        File.WriteAllText(Path.Combine(_places.Shared, "friend.json"), "after");
        File.WriteAllText(_places.Preferences!, "after");
    }

    private static Backup On(BackupKind kind, int day)
    {
        return new Backup($"{kind}{day}", kind, new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero).AddDays(day), 1);
    }

    [Fact]
    public void ABackupHoldsTheDatabaseTheProjectTheSettingsAndTheSharedPricesAndNoCapture()
    {
        // Beside the settings, where the captures and the journals are.
        Directory.CreateDirectory(_directory.Combine("app", "captures"));
        File.WriteAllText(_directory.Combine("app", "captures", "game.d3bcap"), "ticket");

        var backup = _store.Make(BackupKind.Manual)!;

        using var archive = ZipFile.OpenRead(backup.Path);

        Assert.Equal(["app.json", "d3b.db", "shared/friend.json", "studio/profiles/farm.json"], archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal));
        Assert.Equal([backup], _store.List());
        Assert.Equal([backup.Path], Directory.EnumerateFiles(_places.Folder));
    }

    [Fact]
    public void ARestorationPutsEverythingBackAndKeepsWhatItReplaced()
    {
        _store.Ask(_store.Make(BackupKind.Manual)!);
        Change();
        _time.Advance(TimeSpan.FromMinutes(1));

        var next = new BackupStore(_places, _time);
        var restoration = next.RestoreAsked()!;

        Assert.Null(restoration.Failure);
        Assert.Equal(["before", "before", "before", "before"], Everything());
        Assert.False(File.Exists(Path.Combine(_places.Studio, "profiles", "new.json")));
        Assert.Null(next.RestoreAsked());
        Assert.Equal([BackupKind.Replaced, BackupKind.Manual], next.List().Select(backup => backup.Kind));

        // What it replaced comes back the same way.
        next.Ask(next.List()[0]);
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Null(next.RestoreAsked()!.Failure);
        Assert.Equal(["after", "after", "after", "after"], Everything());
        Assert.True(File.Exists(Path.Combine(_places.Studio, "profiles", "new.json")));
    }

    [Fact]
    public void ABackupThatIsNoneLeavesEverythingAsItWas()
    {
        var backup = _store.Make(BackupKind.Manual)!;

        Change();
        File.WriteAllText(backup.Path, "no archive");
        _store.Ask(backup);

        Assert.NotNull(_store.RestoreAsked()!.Failure);
        Assert.Equal(["after", "after", "after", "after"], Everything());
        Assert.Null(_store.Asked);
    }

    [Fact]
    public void ARestorationThatFailsHalfWayComesBackWhole()
    {
        _store.Ask(_store.Make(BackupKind.Manual)!);
        Change();

        // The settings cannot be replaced: the database and the project already were.
        using (new FileStream(_places.Preferences!, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.NotNull(_store.RestoreAsked()!.Failure);

        Assert.Equal(["after", "after", "after", "after"], Everything());
        Assert.True(File.Exists(Path.Combine(_places.Studio, "profiles", "new.json")));
    }

    [Fact]
    public void ADamagedDatabaseIsReplacedAndItsFilesAreKept()
    {
        var backup = _store.Make(BackupKind.Manual)!;

        File.WriteAllText(_places.Database, "This is no database, and SQLite says so when it reads it.");
        Assert.Equal(DatabaseTrouble.Damaged, BackupStore.TroubleOf(_places.Database));
        _store.Ask(backup);

        Assert.Null(_store.RestoreAsked()!.Failure);
        Assert.Equal("before", Value());
        Assert.Single(Directory.EnumerateFiles(Assert.Single(Directory.EnumerateDirectories(_places.Folder, "damaged-*")), "d3b.db", SearchOption.AllDirectories));
    }

    [Fact]
    public void ADatabaseThatCannotBeCopiedMakesNoBackupAndSaysWhy()
    {
        File.WriteAllText(_places.Database, "This is no database, and SQLite says so when it reads it.");

        Assert.Null(_store.Make(BackupKind.Daily));
        Assert.NotNull(_store.Failure);
        Assert.Empty(Directory.EnumerateFiles(_places.Folder));
    }

    [Fact]
    public void TheSecondFolderGetsACopyAndItsAbsenceDoesNotLoseTheFirst()
    {
        var second = new BackupStore(_places with { SecondFolder = _directory.Combine("second") }, _time);
        var backup = second.Make(BackupKind.Daily)!;

        Assert.True(File.Exists(_directory.Combine("second", Path.GetFileName(backup.Path))));
        Assert.Null(second.Failure);

        // A file where the folder should be.
        var none = new BackupStore(_places with { SecondFolder = _places.Preferences }, _time);

        Assert.NotNull(none.Make(BackupKind.Manual));
        Assert.NotNull(none.Failure);
    }

    [Fact]
    public void TheDaysBackupIsDueOnceADay()
    {
        Assert.True(_store.IsDailyDue());
        _store.Make(BackupKind.Daily);
        Assert.False(_store.IsDailyDue());
        _time.Advance(TimeSpan.FromDays(1));
        Assert.True(_store.IsDailyDue());
    }

    [Fact]
    public void SevenDaysThenAWeeksLastAreKeptAndNoneAskedForIsDeleted()
    {
        Backup[] all = [.. Enumerable.Range(0, 60).Select(day => On(BackupKind.Daily, day)), .. Enumerable.Range(0, 5).Select(day => On(BackupKind.Version, day)), .. Enumerable.Range(0, 9).Select(day => On(BackupKind.Manual, day))];
        var kept = all.Except(BackupStore.Past(all)).ToLookup(backup => backup.Kind);

        // October 1st 2026 is a Thursday: past the last seven days, the Sundays, but for the week the seven days cut.
        Assert.Equal([59, 58, 57, 56, 55, 54, 53, 52, 45, 38, 31], kept[BackupKind.Daily].Select(backup => (backup.At - On(BackupKind.Daily, 0).At).Days).OrderDescending());
        Assert.Equal(3, kept[BackupKind.Version].Count());
        Assert.Equal(9, kept[BackupKind.Manual].Count());
    }

    [Fact]
    public async Task ALaterVersionsDatabaseIsLeftAsItIs()
    {
        await using var storage = new TestStorage();

        await storage.StartedAsync();

        await using (var connection = new SqliteConnection(storage.Settings.ConnectionString))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);

            await using var command = connection.CreateCommand();

            command.CommandText = "INSERT INTO __EFMigrationsHistory VALUES ('29990101000000_Later', '99')";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var before = await File.ReadAllBytesAsync(storage.Settings.Path, TestContext.Current.CancellationToken);

        await using var next = new TestStorage(storage.Settings.Path);
        var failure = await next.Services.GetServices<IHostPreparation>().OfType<StoragePreparation>().Single().PrepareAsync(TestContext.Current.CancellationToken);

        Assert.Contains("later version", failure, StringComparison.Ordinal);
        Assert.Equal(before, await File.ReadAllBytesAsync(storage.Settings.Path, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("Clues", true)]
    [InlineData("Clues", false)]
    public async Task AMigrationRunsOnlyOnceTheDatabaseIsBackedUp(string migration, bool mayWrite)
    {
        await using var storage = new TestStorage();

        Directory.CreateDirectory(Path.GetDirectoryName(storage.Settings.Path)!);

        await using (var context = await storage.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken))
            await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);

        var store = storage.Services.GetRequiredService<BackupStore>();

        // A file where the backups' folder should be: nothing can be written there.
        if (!mayWrite)
            await File.WriteAllTextAsync(store.Places.Folder, "", TestContext.Current.CancellationToken);

        var failure = await storage.Services.GetServices<IHostPreparation>().OfType<StoragePreparation>().Single().PrepareAsync(TestContext.Current.CancellationToken);

        await using var after = await storage.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
        var last = (await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)).Last();

        if (mayWrite)
        {
            Assert.Null(failure);
            Assert.Equal(BackupKind.Version, Assert.Single(store.List()).Kind);
            Assert.DoesNotContain("_" + migration, last, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("could not be backed up", failure, StringComparison.Ordinal);
            Assert.EndsWith("_" + migration, last, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThePlacesAreReadFromTheHostsConfiguration()
    {
        var places = BackupPlaces.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [StorageSettings.PathKey] = _places.Database,
            [Studio.Assets.StudioSettings.PathKey] = _places.Studio,
            [BackupPlaces.PreferencesKey] = _places.Preferences,
        }).Build());

        Assert.Equal(_places, places);
    }
}
