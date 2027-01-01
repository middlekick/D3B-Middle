using D3B.Bot.Hosting;
using D3B.Storage.Accounts;
using D3B.Storage.Archmonsters;
using D3B.Storage.Backups;
using D3B.Storage.Banks;
using D3B.Storage.Breeding;
using D3B.Storage.Crafts;
using D3B.Storage.Dungeons;
using D3B.Storage.Events;
using D3B.Storage.Fights;
using D3B.Storage.Graphics;
using D3B.Storage.Harvests;
using D3B.Storage.Ledgers;
using D3B.Storage.Npcs;
using D3B.Storage.Prices;
using D3B.Storage.Quests;
using D3B.Storage.Runs;
using D3B.Storage.Smithmagic;
using D3B.Storage.Stocks;
using D3B.Storage.TreasureHunts;
using D3B.Storage.Variables;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace D3B.Storage;

/// <summary>Opens the database before the host starts: creates it, applies its migrations, and reads the accounts, the graphics learned, the resources' growing back, the fights' placement cells, the NPCs learned, the runs, the characters' variables and the banks last read (D100, D138, D145, D146, D275, D298, D383, D623).</summary>
/// <remarks>
/// The migration that drops the profiles, presets and runs (D304) is preceded once by a copy of the database beside it,
/// <c>d3b.before-studio.db</c>, the owner's choice: nothing it drops is lost for good. Any migration is preceded by a backup, without
/// which it does not run, and a database damaged, or changed by a later version, is left as it is (D732).
/// </remarks>
internal sealed class StoragePreparation : IHostPreparation
{
    /// <summary>The name of the migration that drops the profiles, presets and runs (D304).</summary>
    public const string StudioMigration = "Studio";

    /// <summary>The name of the copy made before it, beside the database.</summary>
    public const string StudioCopy = "d3b.before-studio.db";

    private readonly StorageSettings _settings;
    private readonly BackupStore _backups;
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly AccountBook _accounts;
    private readonly GraphicRecorder _graphics;
    private readonly RegrowthRecorder _regrowths;
    private readonly SightingRecorder _sightings;
    private readonly PlacementRecorder _placements;
    private readonly NpcRecorder _npcs;
    private readonly RunBook _runs;
    private readonly OperationRecorder _operations;
    private readonly VariableRecorder _variables;
    private readonly BankRecorder _banks;
    private readonly StockRecorder _stocks;
    private readonly StockRuleBook _rules;
    private readonly PriceRecorder _prices;
    private readonly ShareFolder _shared;
    private readonly CrushRecorder _crushes;
    private readonly RuneRecorder _runes;
    private readonly CraftRecorder _crafts;
    private readonly BreedingRecorder _mounts;
    private readonly ClueRecorder _clues;
    private readonly ArchmonsterRecorder _archmonsters;
    private readonly DungeonPassRecorder _dungeons;
    private readonly FightRecorder _fights;
    private readonly QuestRecorder _quests;
    private readonly EventBook _events;
    private readonly ILogger<StoragePreparation> _log;

    public StoragePreparation(StorageSettings settings, BackupStore backups, IDbContextFactory<StorageContext> contexts, AccountBook accounts, GraphicRecorder graphics, RegrowthRecorder regrowths, SightingRecorder sightings, PlacementRecorder placements, NpcRecorder npcs, RunBook runs, OperationRecorder operations, VariableRecorder variables, BankRecorder banks, StockRecorder stocks, StockRuleBook rules, PriceRecorder prices, ShareFolder shared, CrushRecorder crushes, RuneRecorder runes, CraftRecorder crafts, BreedingRecorder mounts, ClueRecorder clues, ArchmonsterRecorder archmonsters, QuestRecorder quests, DungeonPassRecorder dungeons, FightRecorder fights, EventBook events, ILogger<StoragePreparation> log)
    {
        _settings = settings;
        _backups = backups;
        _contexts = contexts;
        _accounts = accounts;
        _graphics = graphics;
        _regrowths = regrowths;
        _sightings = sightings;
        _placements = placements;
        _npcs = npcs;
        _runs = runs;
        _operations = operations;
        _variables = variables;
        _banks = banks;
        _stocks = stocks;
        _rules = rules;
        _prices = prices;
        _shared = shared;
        _crushes = crushes;
        _runes = runes;
        _crafts = crafts;
        _mounts = mounts;
        _clues = clues;
        _archmonsters = archmonsters;
        _dungeons = dungeons;
        _fights = fights;
        _quests = quests;
        _events = events;
        _log = log;
    }

    public async Task<string?> PrepareAsync(CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settings.Path)!);

            switch (BackupStore.TroubleOf(_settings.Path))
            {
                case DatabaseTrouble.Newer:
                    return $"The database {_settings.Path} was changed by a later version of D3B, which this one would damage: start the latest version. Nothing was changed.";
                case DatabaseTrouble.Damaged:
                    return $"The database {_settings.Path} is damaged: restore a backup of {_backups.Places.Folder}. Nothing was changed.";
            }

            var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

            await using (context.ConfigureAwait(false))
            {
                var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();

                if (File.Exists(_settings.Path) && pending.Any(migration => migration.EndsWith("_" + StudioMigration, StringComparison.Ordinal)))
                    await CopyAsync(cancellationToken).ConfigureAwait(false);

                if (File.Exists(_settings.Path) && pending.Count > 0)
                {
                    if (_backups.Make(BackupKind.Version) is not { } backup)
                        return $"The database {_settings.Path} could not be backed up before this version changes it: {_backups.Failure} Nothing was changed.";

                    StorageLog.BackedUp(_log, backup.Path, backup.Bytes);
                }

                await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            }

            await _accounts.LoadAsync(cancellationToken).ConfigureAwait(false);

            var graphics = await _graphics.LoadAsync(cancellationToken).ConfigureAwait(false);
            var regrowths = await _regrowths.LoadAsync(cancellationToken).ConfigureAwait(false);
            var sightings = await _sightings.LoadAsync(cancellationToken).ConfigureAwait(false);
            var placements = await _placements.LoadAsync(cancellationToken).ConfigureAwait(false);
            var (npcs, questions, outcomes) = await _npcs.LoadAsync(cancellationToken).ConfigureAwait(false);

            var variables = await _variables.LoadAsync(cancellationToken).ConfigureAwait(false);
            var banks = await _banks.LoadAsync(cancellationToken).ConfigureAwait(false);

            await _stocks.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _rules.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _prices.LoadAsync(cancellationToken).ConfigureAwait(false);
            _shared.Load();
            await _crushes.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _runes.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _crafts.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _mounts.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _clues.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _archmonsters.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _dungeons.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _fights.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _quests.LoadAsync(cancellationToken).ConfigureAwait(false);

            var cut = await _runs.CloseAsync(cancellationToken).ConfigureAwait(false);
            await _runs.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _operations.LoadAsync(cancellationToken).ConfigureAwait(false);
            await _events.LoadAsync(cancellationToken).ConfigureAwait(false);

            // Each character's last one: the app offers to go on with it, and never does by itself (D771).
            foreach (var run in cut.GroupBy(run => (run.AccountId, run.CharacterId)).Select(runs => runs.MaxBy(run => run.LastAt)!))
                _events.Note(new KeptEvent { Kind = EventKind.Cut, AccountId = run.AccountId, CharacterId = run.CharacterId, Name = run.CharacterName, Activity = run.Title ?? run.Activity });

            StorageLog.Opened(_log, _settings.Path, _accounts.Accounts.Count, _accounts.Characters.Count, graphics, regrowths, sightings, placements, npcs, questions, outcomes, _runs.Runs.Count, variables, banks);

            return null;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException or DbUpdateException)
        {
            return $"The database {_settings.Path} does not open: {exception.Message} Close what else holds it, or name another file with --{StorageSettings.PathKey} <file>.";
        }
    }

    private async Task CopyAsync(CancellationToken cancellationToken)
    {
        var copy = Path.Combine(Path.GetDirectoryName(_settings.Path)!, StudioCopy);

        // Once: a copy already there is the database before the first migration that dropped them.
        if (File.Exists(copy))
            return;

        // SQLite's own backup, so that the copy is whole, its journal included, whatever else reads the file.
        var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _settings.Path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());

        await using (source.ConfigureAwait(false))
        {
            var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = copy, Pooling = false }.ToString());

            await using (target.ConfigureAwait(false))
            {
                await source.OpenAsync(cancellationToken).ConfigureAwait(false);
                await target.OpenAsync(cancellationToken).ConfigureAwait(false);
                source.BackupDatabase(target);
            }
        }

        StorageLog.CopiedBeforeStudio(_log, _settings.Path, copy);
    }
}
