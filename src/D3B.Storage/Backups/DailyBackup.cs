using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Backups;

/// <summary>Makes the day's backup as the host starts, then at each day's change while it runs (D732).</summary>
internal sealed class DailyBackup : BackgroundService
{
    private static readonly TimeSpan _between = TimeSpan.FromHours(1);

    private readonly BackupStore _store;
    private readonly TimeProvider _time;
    private readonly ILogger<DailyBackup> _log;

    public DailyBackup(BackupStore store, TimeProvider time, ILogger<DailyBackup> log)
    {
        _store = store;
        _time = time;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Off the host's start, which waits for this method's first wait.
        await Task.Yield();

        using var timer = new PeriodicTimer(_between, _time);

        do
        {
            if (!_store.IsDailyDue())
                continue;

            if (_store.Make(BackupKind.Daily) is { } backup)
                StorageLog.BackedUp(_log, backup.Path, backup.Bytes);

            if (_store.Failure is { } failure)
                StorageLog.NotBackedUp(_log, BackupKind.Daily, failure);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
