using System.Collections.Immutable;
using System.Text.Json;
using D3B.Bot.Smithmagic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Smithmagic;

/// <summary>Keeps every item crushed, read back before the host starts (D718).</summary>
internal sealed class CrushRecorder : EntryRecorder<Crush>
{
    private readonly CrushBook _book;
    private readonly ILogger<CrushRecorder> _log;

    public CrushRecorder(IDbContextFactory<StorageContext> contexts, CrushBook book, ILogger<CrushRecorder> log)
        : base(contexts)
    {
        _book = book;
        _log = log;
        _book.Crushed += Queue;
    }

    internal static ImmutableSortedDictionary<int, int> Read(string json)
    {
        return JsonSerializer.Deserialize<ImmutableSortedDictionary<int, int>>(json) ?? ImmutableSortedDictionary<int, int>.Empty;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await Contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Crushes.AsNoTracking().OrderBy(crush => crush.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

            _book.Remember(kept.Select(crush => new Crush(crush.ServerId, crush.ItemId, crush.Level, crush.At, crush.Count, Read(crush.Lines), crush.Least, crush.Most, Read(crush.Runes), crush.Worth, crush.Price)));
        }
    }

    public override void Dispose()
    {
        _book.Crushed -= Queue;
        base.Dispose();
    }

    protected override object RowOf(Crush entry)
    {
        return new KeptCrush
        {
            ServerId = entry.ServerId,
            ItemId = entry.ItemId,
            Level = entry.Level,
            At = entry.At,
            Count = entry.Count,
            Lines = JsonSerializer.Serialize(entry.Lines),
            Least = entry.Least,
            Most = entry.Most,
            Runes = JsonSerializer.Serialize(entry.Runes),
            Worth = entry.Worth,
            Price = entry.Price,
        };
    }

    protected override void Failed(Exception exception)
    {
        StorageLog.CrushesFailed(_log, exception);
    }
}
