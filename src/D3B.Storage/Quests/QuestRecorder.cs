using System.Collections.Immutable;
using System.Globalization;
using System.Threading.Channels;
using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Storage.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Quests;

/// <summary>Keeps how the quests' objectives were met and where the notices hang, so that what the player showed once is done again (D664, D665).</summary>
/// <remarks>
/// As the prices' recorder does (D654): read back before the host starts, what is learned queued on the connection's thread and
/// written by the recorder's own loop. A write that fails is logged.
/// </remarks>
internal sealed class QuestRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly QuestBook _book;
    private readonly ILogger<QuestRecorder> _log;
    private readonly Channel<(object? Kept, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(object?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public QuestRecorder(IDbContextFactory<StorageContext> contexts, QuestBook book, ILogger<QuestRecorder> log)
    {
        _contexts = contexts;
        _book = book;
        _log = log;
        _book.LessonLearned += OnLesson;
        _book.LessonForgotten += OnForgotten;
        _book.NoticeLearned += OnNotice;
        _book.Hands.Changed += OnHand;
        _book.Times.Measured += OnTime;
    }

    // The replies, then each act of a step shown (D705), as map:npc:element:item:replies: one written before has none.
    private static string Text(QuestLesson lesson)
    {
        return string.Join(';', lesson.Acts.Select(act => string.Create(CultureInfo.InvariantCulture, $"{act.MapId}:{act.NpcId}:{act.ElementId}:{act.ItemId}:{Text(act.Replies)}")).Prepend(Text(lesson.Replies)));
    }

    private static string Text(ImmutableArray<int> replies)
    {
        return string.Join(',', replies.Select(reply => reply.ToString(CultureInfo.InvariantCulture)));
    }

    private static ImmutableArray<int> Replies(string text)
    {
        return [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(reply => int.Parse(reply, CultureInfo.InvariantCulture))];
    }

    private static QuestLesson LessonOf(KeptLesson kept)
    {
        var parts = kept.Replies.Split(';');

        return new QuestLesson(kept.ObjectiveId, kept.MapId, kept.NpcId, kept.ElementId, Replies(parts[0]))
        {
            Acts = [.. parts.Skip(1).Select(part => part.Split(':')).Select(act => new QuestAct(
                long.Parse(act[0], CultureInfo.InvariantCulture),
                int.Parse(act[1], CultureInfo.InvariantCulture),
                int.Parse(act[2], CultureInfo.InvariantCulture),
                int.Parse(act[3], CultureInfo.InvariantCulture),
                Replies(act[4])))],
        };
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var lesson in await context.Lessons.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                _book.Remember(LessonOf(lesson));

            foreach (var notice in await context.Notices.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                _book.Remember(new WantedNotice(notice.MapId, notice.ElementId, notice.QuestId));

            _book.Hands.Remember((await context.QuestHands.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                .Where(hand => hand.Reason is not null)
                .Select(hand => new QuestHand(new CharacterKey(hand.AccountId, hand.CharacterId), hand.Name, hand.QuestId, hand.ObjectiveId, hand.Reason!.Text, hand.At) { DoneAt = hand.DoneAt }));
            _book.Times.Remember((await context.QuestTimes.AsNoTracking().OrderBy(time => time.Id).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(time => new QuestTime(time.Kind, time.Seconds, time.At)));
        }
    }

    /// <summary>Waits until every place learned so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _book.LessonLearned -= OnLesson;
        _book.LessonForgotten -= OnForgotten;
        _book.NoticeLearned -= OnNotice;
        _book.Hands.Changed -= OnHand;
        _book.Times.Measured -= OnTime;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (kept, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                if (kept is not null)
                    await WriteAsync(kept, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.QuestsFailed(_log, exception);
            }

            written?.SetResult();
        }
    }

    private void OnLesson(QuestLesson lesson)
    {
        _queue.Writer.TryWrite((new KeptLesson { ObjectiveId = lesson.ObjectiveId, MapId = lesson.MapId, NpcId = lesson.NpcId, ElementId = lesson.ElementId, Replies = Text(lesson) }, null));
    }

    // The objective alone: in its turn, so that a step put back at once is written after.
    private void OnForgotten(int objectiveId)
    {
        _queue.Writer.TryWrite((objectiveId, null));
    }

    private void OnNotice(WantedNotice notice)
    {
        _queue.Writer.TryWrite((new KeptNotice { QuestId = notice.QuestId, MapId = notice.MapId, ElementId = notice.ElementId }, null));
    }

    private void OnHand(QuestHand hand)
    {
        _queue.Writer.TryWrite((new KeptHand { AccountId = hand.Character.AccountId, CharacterId = hand.Character.CharacterId, QuestId = hand.QuestId, ObjectiveId = hand.ObjectiveId, Name = hand.Name, Reason = RunReason.Of(hand.Reason), At = hand.At, DoneAt = hand.DoneAt }, null));
    }

    private void OnTime(QuestTime time)
    {
        _queue.Writer.TryWrite((new KeptQuestTime { Kind = time.Kind, Seconds = time.Seconds, At = time.At }, null));
    }

    // The last way seen replaces the one before.
    private async Task WriteAsync(object kept, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            if (kept is int forgotten)
            {
                await context.Lessons.Where(known => known.ObjectiveId == forgotten).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

                return;
            }

            var isKnown = kept switch
            {
                KeptLesson lesson => await context.Lessons.AnyAsync(known => known.ObjectiveId == lesson.ObjectiveId, cancellationToken).ConfigureAwait(false),
                KeptNotice notice => await context.Notices.AnyAsync(known => known.QuestId == notice.QuestId, cancellationToken).ConfigureAwait(false),
                KeptHand hand => await context.QuestHands.AnyAsync(known => known.AccountId == hand.AccountId && known.CharacterId == hand.CharacterId && known.QuestId == hand.QuestId && known.ObjectiveId == hand.ObjectiveId, cancellationToken).ConfigureAwait(false),
                _ => false,
            };

            context.Entry(kept).State = isKnown ? EntityState.Modified : EntityState.Added;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
