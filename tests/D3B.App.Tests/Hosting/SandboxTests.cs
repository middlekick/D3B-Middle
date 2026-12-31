using D3B.App.Hosting;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Backups;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace D3B.App.Tests.Hosting;

/// <summary>The app over a folder of its own (D772).</summary>
public sealed class SandboxTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _directory.Dispose();
    }

    [Fact]
    public void AnOrdinaryStartIsNoSandbox()
    {
        Assert.Null(Sandbox.FolderOf([]));
        Assert.Null(Sandbox.FolderOf(["--Storage:Path", "d3b.db"]));
        Assert.Equal(_directory.Combine("sand"), Sandbox.FolderOf(["--Sandbox:Path", _directory.Combine("sand")]));
    }

    [Fact]
    public void TheSandboxCopiesTheProfilesOnceAndNamesNoneOfTheOwnersFiles()
    {
        var owner = _directory.Combine("owner");
        var folder = _directory.Combine("sand");
        var profile = Path.Combine(owner, "studio", "profiles", "one.json");

        Directory.CreateDirectory(Path.GetDirectoryName(profile)!);
        File.WriteAllText(profile, "owner");
        File.WriteAllText(Path.Combine(owner, "d3b.db"), "owner");

        // Even a command line that names the owner's database.
        string[] asked = ["--Storage:Path", Path.Combine(owner, "d3b.db"), "--Sandbox:Path", folder];
        var args = Sandbox.Prepare(folder, asked, Path.Combine(owner, "studio"), DateTimeOffset.UnixEpoch.AddYears(57));
        var configuration = new ConfigurationBuilder().AddCommandLine(args).Build();
        var places = BackupPlaces.Read(configuration);

        Assert.All([places.Database, places.Studio, places.Folder, places.Shared, configuration["Journal:Directory"]!, configuration["Network:Captures:Directory"]!, Sandbox.PreferencesOf(folder)], path => Assert.StartsWith(folder, path, StringComparison.Ordinal));

        var copy = Path.Combine(folder, "studio", "profiles", "one.json");

        Assert.Equal("owner", File.ReadAllText(copy));

        // What is changed there stays there, from one start to the next.
        File.WriteAllText(copy, "tried");
        Sandbox.Prepare(folder, asked, Path.Combine(owner, "studio"), DateTimeOffset.UnixEpoch.AddYears(58));

        Assert.Equal(("tried", "owner", "owner"), (File.ReadAllText(copy), File.ReadAllText(profile), File.ReadAllText(Path.Combine(owner, "d3b.db"))));

        using var context = new StorageContext(new DbContextOptionsBuilder<StorageContext>().UseSqlite(new StorageSettings { Path = places.Database }.ConnectionString).Options);

        Assert.Equal((3, 42, 3), (context.Characters.Count(), context.Runs.Count(), context.Events.Count()));
        Assert.Empty(context.Database.GetPendingMigrations());
    }
}
