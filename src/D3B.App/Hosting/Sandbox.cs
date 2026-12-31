using D3B.Bot.Activities;
using D3B.Bot.Journal;
using D3B.Bot.Localization;
using D3B.Network.Relay;
using D3B.Storage;
using D3B.Storage.Accounts;
using D3B.Storage.Events;
using D3B.Storage.Runs;
using D3B.Studio.Assets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace D3B.App.Hosting;

/// <summary>
/// The app over a folder of its own, asked for with <c>--Sandbox:Path &lt;folder&gt;</c>: made-up characters and sessions, a copy of
/// the owner's profiles, and none of the owner's files written to (D772).
/// </summary>
/// <remarks>The game is the real one: a character that plays there spends its real kamas. The app says so as long as it runs.</remarks>
internal static class Sandbox
{
    /// <summary>The setting naming the sandbox's folder.</summary>
    public const string PathKey = "Sandbox:Path";

    private const int Days = 14;

    /// <summary>Gets the folder of the sandbox a command line asks for.</summary>
    /// <param name="args">The command line.</param>
    /// <returns>Its folder, whole; <see langword="null"/> for the app over the owner's own files.</returns>
    public static string? FolderOf(string[] args)
    {
        return new ConfigurationBuilder().AddCommandLine(args).Build()[PathKey] is { Length: > 0 } folder ? Path.GetFullPath(folder) : null;
    }

    /// <summary>Gets where the sandbox keeps what the app remembers.</summary>
    /// <param name="folder">The sandbox's folder.</param>
    /// <returns>The file.</returns>
    public static string PreferencesOf(string folder)
    {
        return Path.Combine(folder, "app.json");
    }

    /// <summary>Makes the sandbox the first time, then has everything the app writes go there.</summary>
    /// <param name="folder">The sandbox's folder.</param>
    /// <param name="args">The command line.</param>
    /// <param name="profiles">The owner's profiles, copied once.</param>
    /// <param name="now">When its made-up sessions end.</param>
    /// <returns>The command line, which names the sandbox's files after whatever it named before: the last one wins.</returns>
    public static string[] Prepare(string folder, string[] args, string profiles, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(args);

        var database = Path.Combine(folder, "d3b.db");
        var studio = Path.Combine(folder, "studio");

        Directory.CreateDirectory(folder);

        if (!Directory.Exists(studio) && Directory.Exists(profiles))
            Copy(profiles, studio);

        if (!File.Exists(database))
            Fill(database, now);

        return
        [
            .. args,
            "--" + StorageSettings.PathKey, database,
            "--" + StudioSettings.PathKey, studio,
            "--" + JournalFiles.DirectoryKey, Path.Combine(folder, "journals"),
            "--" + RelaySettings.CapturesDirectoryKey, Path.Combine(folder, "captures"),
        ];
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);

        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(to, Path.GetRelativePath(from, file));

            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    // Enough for the pages to have something to show: three characters no one plays, two weeks of sessions, a few things to look at.
    private static void Fill(string database, DateTimeOffset now)
    {
        using var context = new StorageContext(new DbContextOptionsBuilder<StorageContext>().UseSqlite(new StorageSettings { Path = database }.ConnectionString).Options);

        context.Database.Migrate();
        context.Accounts.Add(new KnownAccount { Id = 1, Nickname = "Sandbox", Tag = "0001", FirstSeen = now.AddDays(-Days), LastSeen = now });

        (long Id, string Name, int Breed, int Level)[] characters = [(1, "Sandbox-Cra", 9, 200), (2, "Sandbox-Eni", 7, 154), (3, "Sandbox-Sram", 4, 60)];

        foreach (var (id, name, breed, level) in characters)
        {
            context.Characters.Add(new KnownCharacter { AccountId = 1, Id = id, Name = name, BreedId = breed, IsFemale = id is 2, Level = level, LastPlayed = now });

            for (var day = 1; day <= Days; day++)
            {
                var start = now.AddDays(-day).AddHours(id);
                var lasted = TimeSpan.FromMinutes(40 + (13 * day % 80));
                var isFailed = (day + id) % 6 is 0;

                context.Runs.Add(new RunRecord
                {
                    AccountId = 1,
                    CharacterId = id,
                    CharacterName = name,
                    Title = "Sandbox " + id,
                    Activity = "Sandbox",
                    StartedAt = start,
                    LastAt = start + lasted,
                    EndedAt = start + lasted,
                    Outcome = isFailed ? ActivityOutcome.Failed : ActivityOutcome.Done,
                    Reasons = isFailed ? [RunReason.Of(ActivityRun.CutShort)] : [],
                    FightsWon = 20 + day,
                    FightsLost = day % 3,
                    Deaths = day % 4,
                    Experience = 90_000L * day * level,
                    Kamas = 6_000L * day,
                });
            }

            context.Events.Add(new KeptEvent { Id = (int)id, Kind = id is 1 ? EventKind.Failed : id is 2 ? EventKind.Done : EventKind.LevelUp, At = now.AddDays(-id), LastAt = now.AddDays(-id), AccountId = 1, CharacterId = id, Name = name, Activity = "Sandbox " + id, Level = id is 3 ? level : null, Reason = id is 1 ? RunReason.Of(new GameText(LocalizedText.Invariant("Sandbox"), [])) : null });
        }

        context.SaveChanges();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }
}
