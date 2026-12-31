using System.Collections.Frozen;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Migrations;

namespace D3B.Storage.Backups;

/// <summary>Makes, checks, sorts out and puts back the backups of what D3B keeps (D732).</summary>
/// <remarks>
/// <para>
/// It needs no host: the app reads the backups and asks for one to be put back even when the database does not open. A backup is
/// whole or is not there: it is written beside its place, its database opened and checked, then renamed.
/// </para>
/// <para>
/// Putting one back waits for the next start, before anything is open (<see cref="RestoreAsked"/>): what it replaces is backed up
/// first, and comes back if anything fails.
/// </para>
/// </remarks>
public sealed class BackupStore
{
    private const string Prefix = "d3b-";
    private const string Extension = ".zip";
    private const string Stamp = "yyyyMMdd-HHmmss";
    private const string Request = "restore.txt";
    private const string DatabaseEntry = "d3b.db";
    private const string PreferencesEntry = "app.json";
    private const string StudioEntries = "studio/";
    private const string SharedEntries = "shared/";
    private const int Days = 7;
    private const int Weeks = 4;
    private const int Others = 3;

    private static readonly FrozenSet<string> _known = typeof(BackupStore).Assembly.GetTypes().Select(type => type.GetCustomAttribute<MigrationAttribute>()?.Id).OfType<string>().ToFrozenSet(StringComparer.Ordinal);

    private readonly TimeProvider _time;
    private readonly Lock _lock = new();

    /// <summary>Gets or sets what is backed up, and where: the second folder changes while the app runs.</summary>
    public BackupPlaces Places { get; set; }

    /// <summary>Gets why the last backup of this run could not be made or copied to the second folder, if it could not.</summary>
    public string? Failure { get; private set; }

    /// <summary>Gets the backup asked to be put back at the next start, if one is.</summary>
    public string? Asked => File.Exists(RequestPath) && File.ReadAllText(RequestPath).Trim() is { Length: > 0 } name ? name : null;

    private string RequestPath => Path.Combine(Places.Folder, Request);

    /// <summary>Initializes a new instance of the <see cref="BackupStore"/> class.</summary>
    /// <param name="places">What is backed up, and where.</param>
    /// <param name="time">The clock.</param>
    public BackupStore(BackupPlaces places, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(time);

        Places = places;
        _time = time;
    }

    /// <summary>Chooses the backups to delete: past seven days and the last of each of four weeks, past three of the others, never one asked for.</summary>
    /// <param name="backups">The backups kept.</param>
    /// <returns>Those to delete.</returns>
    internal static IEnumerable<Backup> Past(IReadOnlyCollection<Backup> backups)
    {
        var older = backups.Where(backup => backup.Kind is BackupKind.Daily).OrderByDescending(backup => backup.At).Skip(Days).ToList();
        var weekly = older.GroupBy(backup => (ISOWeek.GetYear(backup.At.DateTime), ISOWeek.GetWeekOfYear(backup.At.DateTime))).Take(Weeks).Select(week => week.First());

        return older.Except(weekly)
            .Concat(new[] { BackupKind.Version, BackupKind.Replaced }.SelectMany(kind => backups.Where(backup => backup.Kind == kind).OrderByDescending(backup => backup.At).Skip(Others)));
    }

    /// <summary>Checks that a database is whole.</summary>
    /// <param name="path">Its file.</param>
    /// <param name="quick">Whether to leave out what takes long: the indexes against their tables.</param>
    /// <returns>What is wrong, or <see langword="null"/> when nothing is.</returns>
    public static string? Check(string path, bool quick = false)
    {
        try
        {
            using var connection = Open(path, SqliteOpenMode.ReadOnly);
            using var command = connection.CreateCommand();

            command.CommandText = quick ? "PRAGMA quick_check(1)" : "PRAGMA integrity_check(1)";

            return command.ExecuteScalar() is "ok" ? null : "SQLite finds it damaged.";
        }
        catch (SqliteException exception)
        {
            return exception.Message;
        }
    }

    /// <summary>Tells what keeps a database from being opened by this version.</summary>
    /// <param name="path">Its file; a missing one has no trouble, it is created.</param>
    /// <returns>The trouble.</returns>
    public static DatabaseTrouble TroubleOf(string path)
    {
        if (!File.Exists(path))
            return DatabaseTrouble.None;

        if (Check(path, quick: true) is not null)
            return DatabaseTrouble.Damaged;

        using var connection = Open(path, SqliteOpenMode.ReadOnly);
        using var command = connection.CreateCommand();

        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name = '__EFMigrationsHistory'";

        if (command.ExecuteScalar() is 0L)
            return DatabaseTrouble.None;

        command.CommandText = "SELECT MigrationId FROM __EFMigrationsHistory";

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            if (!_known.Contains(reader.GetString(0)))
                return DatabaseTrouble.Newer;
        }

        return DatabaseTrouble.None;
    }

    /// <summary>Lists the backups, the latest first.</summary>
    /// <returns>The backups of the first folder.</returns>
    public IReadOnlyList<Backup> List()
    {
        return List(Places.Folder);
    }

    /// <summary>Tells whether the day's backup is still to make.</summary>
    /// <returns>Whether none was made since midnight here.</returns>
    public bool IsDailyDue()
    {
        var today = _time.GetLocalNow().Date;

        return File.Exists(Places.Database) && !List().Any(backup => backup.Kind is BackupKind.Daily && backup.At.LocalDateTime.Date == today);
    }

    /// <summary>Makes a backup, then deletes those past keeping.</summary>
    /// <param name="kind">Why.</param>
    /// <returns>The backup, or <see langword="null"/> when it could not be made: <see cref="Failure"/> says why.</returns>
    public Backup? Make(BackupKind kind)
    {
        lock (_lock)
        {
            Failure = null;

            try
            {
                var backup = Write(kind);

                Sort(Places.Folder);
                CopyToSecond(backup);

                return backup;
            }
            catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Failure = exception.Message;

                return null;
            }
        }
    }

    /// <summary>Asks for a backup to be put back at the next start.</summary>
    /// <param name="backup">The backup.</param>
    public void Ask(Backup backup)
    {
        ArgumentNullException.ThrowIfNull(backup);

        File.WriteAllText(RequestPath, Path.GetFileName(backup.Path));
    }

    /// <summary>Takes back what was asked for the next start.</summary>
    public void Forget()
    {
        File.Delete(RequestPath);
    }

    /// <summary>Puts back the backup asked for, if one was, before anything opens the files.</summary>
    /// <returns>What came of it, or <see langword="null"/> when none was asked for.</returns>
    public Restoration? RestoreAsked()
    {
        if (Asked is not { } name)
            return null;

        // Asked once: a backup that cannot be put back never stops the app from starting again.
        Forget();

        var work = Path.Combine(Places.Folder, "restoring");
        var held = Path.Combine(work, "held");
        var changed = new List<(string Place, string Entry)>();
        var isWhole = false;

        try
        {
            if (Directory.Exists(work))
                Directory.Move(work, Path.Combine(Places.Folder, "interrupted-" + StampNow()));

            var given = Path.Combine(work, "given");

            Directory.CreateDirectory(held);
            ZipFile.ExtractToDirectory(Path.Combine(Places.Folder, Path.GetFileName(name)), given);

            var database = Path.Combine(given, DatabaseEntry);

            if (!File.Exists(database))
                throw new InvalidDataException("It holds no database.");

            if (Check(database) is { } wrong)
                throw new InvalidDataException(wrong);

            if (TroubleOf(database) is DatabaseTrouble.Newer)
                throw new InvalidDataException("A later version of D3B made it.");

            // What a damaged database held cannot be archived: its files are kept as they are then.
            isWhole = File.Exists(Places.Database) && Check(Places.Database) is null;

            if (isWhole && Make(BackupKind.Replaced) is null)
                throw new IOException(Failure);

            // An archive made without the app's settings, by the host alone, leaves them as they are.
            var targets = Targets().Where(target => target.Entry is not PreferencesEntry || File.Exists(Path.Combine(given, PreferencesEntry))).ToList();

            // Everything is held before anything changes: what fails from here on comes back from there.
            foreach (var (place, entry) in targets)
                Copy(place, Path.Combine(held, entry));

            foreach (var target in targets)
            {
                changed.Add(target);
                Delete(target.Place);
                Copy(Path.Combine(given, target.Entry), target.Place);
            }
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new Restoration(name, PutBack(changed, held) ? exception.Message : $"{exception.Message} What it was replacing is whole in {held}.");
        }

        try
        {
            if (!isWhole)
                Directory.Move(held, Path.Combine(Places.Folder, "damaged-" + StampNow()));

            Directory.Delete(work, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The backup is back all the same: what is left there is set aside by the next restoration.
        }

        return new Restoration(name, null);
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());

        connection.Open();

        return connection;
    }

    private static void Delete(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
        else
            File.Delete(path);
    }

    private static void Copy(string from, string to)
    {
        if (File.Exists(from))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to, overwrite: true);
        }

        if (!Directory.Exists(from))
            return;

        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
    }

    // A place that another program holds was not deleted either: the others still come back.
    private static bool PutBack(List<(string Place, string Entry)> changed, string held)
    {
        var isWhole = true;

        foreach (var (place, entry) in changed)
        {
            foreach (var step in new Action[] { () => Delete(place), () => Copy(Path.Combine(held, entry), place) })
            {
                try
                {
                    step();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    isWhole = false;
                }
            }
        }

        return isWhole;
    }

    private static void AddFolder(ZipArchive archive, string folder, string entries)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)))
            AddFile(archive, file, entries + Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/'));
    }

    private static void AddFile(ZipArchive archive, string file, string entry)
    {
        // Shared: the studio and the app may write theirs meanwhile, a file put whole in place of another.
        using var source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var target = archive.CreateEntry(entry, CompressionLevel.Optimal).Open();

        source.CopyTo(target);
    }

    private static List<Backup> List(string folder)
    {
        return Directory.Exists(folder)
            ? [.. new DirectoryInfo(folder).EnumerateFiles(Prefix + "*" + Extension).Select(Read).OfType<Backup>().OrderByDescending(backup => backup.At)]
            : [];
    }

    private static Backup? Read(FileInfo file)
    {
        var parts = Path.GetFileNameWithoutExtension(file.Name)[Prefix.Length..].Split('-');

        return parts.Length is 3
            && DateTimeOffset.TryParseExact(parts[0] + "-" + parts[1], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
            && Enum.TryParse<BackupKind>(parts[2], ignoreCase: true, out var kind)
            ? new Backup(file.FullName, kind, at, file.Length)
            : null;
    }

    private static void Sort(string folder)
    {
        foreach (var past in Past(List(folder)).ToList())
            File.Delete(past.Path);
    }

    private IEnumerable<(string Place, string Entry)> Targets()
    {
        yield return (Places.Database, DatabaseEntry);

        foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
            yield return (Places.Database + suffix, DatabaseEntry + suffix);

        yield return (Places.Studio, StudioEntries.TrimEnd('/'));
        yield return (Places.Shared, SharedEntries.TrimEnd('/'));

        if (Places.Preferences is { } preferences)
            yield return (preferences, PreferencesEntry);
    }

    private string StampNow()
    {
        return _time.GetUtcNow().ToString(Stamp, CultureInfo.InvariantCulture);
    }

    private Backup Write(BackupKind kind)
    {
        Directory.CreateDirectory(Places.Folder);

        var at = _time.GetUtcNow();
        var name = Prefix + at.ToString(Stamp, CultureInfo.InvariantCulture) + "-" + kind.ToString().ToLowerInvariant();
        var copy = Path.Combine(Places.Folder, name + ".db.tmp");
        var temporary = Path.Combine(Places.Folder, name + ".zip.tmp");
        var path = Path.Combine(Places.Folder, name + Extension);

        try
        {
            // SQLite's own backup, so that the copy is whole, its journal included, whatever else reads or writes the file.
            using (var source = Open(Places.Database, SqliteOpenMode.ReadOnly))
            using (var target = Open(copy, SqliteOpenMode.ReadWriteCreate))
                source.BackupDatabase(target);

            using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
            {
                AddFile(archive, copy, DatabaseEntry);
                AddFolder(archive, Places.Studio, StudioEntries);
                AddFolder(archive, Places.Shared, SharedEntries);

                if (Places.Preferences is { } preferences && File.Exists(preferences))
                    AddFile(archive, preferences, PreferencesEntry);
            }

            // Read back from the archive: what counts is what a restoration would get.
            using (var archive = ZipFile.OpenRead(temporary))
                archive.GetEntry(DatabaseEntry)!.ExtractToFile(copy, overwrite: true);

            if (Check(copy) is { } wrong)
                throw new InvalidDataException(wrong);

            File.Move(temporary, path, overwrite: true);

            return new Backup(path, kind, new DateTimeOffset(at.Ticks - at.Ticks % TimeSpan.TicksPerSecond, TimeSpan.Zero), new FileInfo(path).Length);
        }
        finally
        {
            // SQLite may leave its own files beside a copy it only read.
            foreach (var left in new[] { copy, copy + "-wal", copy + "-shm", temporary })
                File.Delete(left);
        }
    }

    // The first folder's backup stands whatever happens to its copy, which a drive unplugged may refuse.
    private void CopyToSecond(Backup backup)
    {
        if (Places.SecondFolder is not { } second)
            return;

        try
        {
            Directory.CreateDirectory(second);
            File.Copy(backup.Path, Path.Combine(second, Path.GetFileName(backup.Path)), overwrite: true);
            Sort(second);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Failure = exception.Message;
        }
    }
}
