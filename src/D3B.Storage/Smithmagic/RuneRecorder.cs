using System.Text.Json;
using D3B.Bot.Smithmagic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Smithmagic;

/// <summary>Keeps every rune put on an item, read back before the host starts (D815).</summary>
internal sealed class RuneRecorder : EntryRecorder<RuneAttempt>
{
    private readonly RuneLog _runes;
    private readonly ILogger<RuneRecorder> _log;

    public RuneRecorder(IDbContextFactory<StorageContext> contexts, RuneLog runes, ILogger<RuneRecorder> log)
        : base(contexts)
    {
        _runes = runes;
        _log = log;
        _runes.Put += Queue;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await Contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Runes.AsNoTracking().OrderBy(rune => rune.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

            _runes.Remember(kept.Select(rune => new RuneAttempt(rune.ServerId, rune.ItemId, rune.Uid, rune.RuneId, rune.At, CrushRecorder.Read(rune.Before), CrushRecorder.Read(rune.After), rune.Price) { Pool = rune.Pool, Power = rune.Power }));
        }
    }

    public override void Dispose()
    {
        _runes.Put -= Queue;
        base.Dispose();
    }

    protected override object RowOf(RuneAttempt entry)
    {
        return new KeptRune
        {
            ServerId = entry.ServerId,
            ItemId = entry.ItemId,
            Uid = entry.Uid,
            RuneId = entry.RuneId,
            At = entry.At,
            Before = JsonSerializer.Serialize(entry.Before),
            After = JsonSerializer.Serialize(entry.After),
            Price = entry.Price,
            Pool = entry.Pool,
            Power = entry.Power,
        };
    }

    protected override void Failed(Exception exception)
    {
        StorageLog.RunesFailed(_log, exception);
    }
}
