using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Crafts;

/// <summary>Keeps every craft, read back before the host starts (D786).</summary>
internal sealed class CraftRecorder : EntryRecorder<CraftMade>
{
    private readonly CraftBook _book;
    private readonly ILogger<CraftRecorder> _log;

    public CraftRecorder(IDbContextFactory<StorageContext> contexts, CraftBook book, ILogger<CraftRecorder> log)
        : base(contexts)
    {
        _book = book;
        _log = log;
        _book.Made += Queue;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await Contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Crafts.AsNoTracking().OrderBy(craft => craft.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

            _book.Remember(kept.Select(craft => new CraftMade(new CharacterKey(craft.AccountId, craft.CharacterId), craft.ServerId, craft.ItemId, craft.Count, craft.JobId, craft.JobLevel, craft.Experience, craft.At)));
        }
    }

    public override void Dispose()
    {
        _book.Made -= Queue;
        base.Dispose();
    }

    protected override object RowOf(CraftMade entry)
    {
        return new KeptCraft
        {
            AccountId = entry.Character.AccountId,
            CharacterId = entry.Character.CharacterId,
            ServerId = entry.ServerId,
            ItemId = entry.ItemId,
            Count = entry.Count,
            JobId = entry.JobId,
            JobLevel = entry.JobLevel,
            Experience = entry.Experience,
            At = entry.At,
        };
    }

    protected override void Failed(Exception exception)
    {
        StorageLog.CraftsFailed(_log, exception);
    }
}
