using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Storage.Ledgers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Runs;

/// <summary>Keeps each run of the host's bots for the statistics, as it goes and once over (D146).</summary>
/// <remarks>
/// <para>
/// It looks at the bots every few seconds, off their loops: a run seen first is written at once; then again when it banked,
/// once a minute while its figures change, and when it is over, so that a crash loses at most a minute of it. The host
/// stopping writes what it has.
/// </para>
/// <para>
/// A profession's experience is told from the character as the run found it; one the bot had not seen then, such as before
/// the server described the professions, counts from the first time this recorder saw it.
/// </para>
/// <para>
/// A run's items are priced at each write, at its server's prices: the last write is its end's, and stays (D737). What it had
/// brought is noted as each hour begins, which tells a run over midnight apart (D738).
/// </para>
/// </remarks>
internal sealed class RunRecorder : BackgroundService
{
    private static readonly TimeSpan _period = TimeSpan.FromSeconds(5);
    // What a run warned of last, kept to this many: a tour may leave hundreds of quests aside.
    private const int MostWarnings = 8;

    private static readonly TimeSpan _writeEvery = TimeSpan.FromMinutes(1);

    // Looked at every few seconds: a longer gap is the computer's sleep, which nothing was done in.
    private static readonly TimeSpan _longestLook = TimeSpan.FromMinutes(1);

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly RunBook _book;
    private readonly OperationRecorder _operations;
    private readonly IServiceProvider _services;
    private readonly TimeProvider _time;
    private readonly ILogger<RunRecorder> _log;
    private readonly Dictionary<ActivityRun, Tracked> _runs = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<(CharacterKey Character, int Server)> _placed = [];

    public RunRecorder(IDbContextFactory<StorageContext> contexts, RunBook book, OperationRecorder operations, IServiceProvider services, TimeProvider time, ILogger<RunRecorder> log)
    {
        _contexts = contexts;
        _book = book;
        _operations = operations;
        _services = services;
        _time = time;
        _log = log;
    }

    private static string Signature(RunRecord record)
    {
        return $"{string.Join(',', record.Items.OrderBy(item => item.Key).Select(item => $"{item.Key}:{item.Value}"))}|{string.Join(',', record.Jobs.Select(job => $"{job.JobId}:{job.Experience}"))}|{record.Banks}|{record.Protectors}|{record.Aggressions}|{record.FightsWon}|{record.FightsLost}|{record.Deaths}|{record.Experience}|{record.Kamas}|{record.Received}|{record.Costs}|{record.Outcome}";
    }

    // Only the prices of what the run brought: what it was worth can be told again, item by item.
    private static Dictionary<int, long> PricesOf(RunRecord record, IReadOnlyDictionary<int, long> prices)
    {
        return record.Items.Keys.Where(prices.ContainsKey).ToDictionary(item => item, item => prices[item]);
    }

    private static DateTimeOffset HourOf(DateTimeOffset at)
    {
        return new DateTimeOffset(at.UtcTicks - (at.UtcTicks % TimeSpan.TicksPerHour), TimeSpan.Zero);
    }

    private static void Fill(RunRecord record, BotActor bot, ActivityRun run, Tracked tracked, DateTimeOffset now, PriceBook prices)
    {
        var statistics = run.Activity.Statistics;

        record.CharacterName = bot.State.Name;
        record.LastAt = run.EndedAt ?? now;
        record.EndedAt = run.EndedAt;
        record.Outcome = run.IsOver ? run.Completion.Result : null;

        // A behavior's step gone, its report goes with it: what it warned of last is kept from the looks before.
        if (run.Activity.Report is { } report)
            tracked.Warnings = report.Warnings;

        record.Reasons = [.. run.Reasons.Concat(tracked.Warnings.Take(MostWarnings)).Select(RunReason.Of)];
        record.Items = run.Items.ToDictionary();
        record.Banks = statistics?.Banks ?? 0;
        record.Protectors = statistics?.Fights.GetValueOrDefault(FightKind.Protector) ?? 0;
        record.Aggressions = statistics?.Fights.GetValueOrDefault(FightKind.Aggression) ?? 0;

        var fights = run.Fights;

        record.FightsWon = fights.Won;
        record.FightsLost = fights.Lost;
        record.Deaths = fights.Deaths;
        record.Experience = fights.Experience;
        record.Kamas = fights.Kamas;
        record.Received = run.Received;
        record.Costs = run.Costs;

        if (bot.State.ServerId is not 0 and var server)
            record.ServerId = server;

        record.Prices = PricesOf(record, prices.For(bot.State.ServerId).Prices);

        if (!run.IsOver && HourOf(now) > HourOf(record.Marks.Count > 0 ? record.Marks[^1].At : record.StartedAt))
            record.Marks = [.. record.Marks, new RunMark(now, record.Kamas, record.Experience, record.FightsWon, record.FightsLost, record.Deaths, record.Items) { Aside = record.Received - record.Costs }];

        var jobs = new List<RunJob>();

        foreach (var job in bot.State.Jobs.Values)
        {
            if (!tracked.Baseline.TryGetValue(job.JobId, out var from))
                tracked.Baseline[job.JobId] = from = (job.Level, job.Experience);

            if (job.Experience > from.Experience || job.Level > from.Level)
                jobs.Add(new RunJob(job.JobId, from.Level, job.Level, Math.Max(0, job.Experience - from.Experience)));
        }

        record.Jobs = jobs;
    }

    // ponytail: what is seen at a look stands for the seconds since the last one, which a long run evens out; the activities' own
    // changes of state would count to the second, if five seconds ever proved too coarse.
    private static RunPhase PhaseOf(ActivityRun run, CharacterState state, long? lastMap, DateTimeOffset now)
    {
        return state.IsFighting ? RunPhase.Fight
            : run.Status is ActivityStatus.Recovering or ActivityStatus.Restarting ? RunPhase.Blocked
            : run.Status is ActivityStatus.Unloading || state.Storage is not null ? RunPhase.Bank
            : run.Status is ActivityStatus.Waiting || run.Activity.WaitingUntil > now ? RunPhase.Wait
            : state.IsWalking || (lastMap is { } map && state.MapId != map) ? RunPhase.Travel
            : RunPhase.Work;
    }

    private static void Count(Tracked tracked, ActivityRun run, CharacterState state, DateTimeOffset now)
    {
        var until = run.EndedAt ?? now;
        var passed = until - tracked.LookedAt;

        if (passed > TimeSpan.Zero)
        {
            var phase = passed > _longestLook ? RunPhase.Wait : PhaseOf(run, state, tracked.LastMap, now);

            tracked.Times[phase] = tracked.Times.GetValueOrDefault(phase) + passed;
            tracked.LookedAt = until;
        }

        tracked.LastMap = state.MapId;
        tracked.Record.Times = tracked.Times.ToDictionary(pair => (int)pair.Key, pair => (long)Math.Round(pair.Value.TotalSeconds));
    }

    /// <summary>Looks at the bots once, and writes what changed; for the tests, which move the clock.</summary>
    /// <param name="cancellationToken">Stops the writes.</param>
    /// <returns>A task that completes once written.</returns>
    internal async Task PollAsync(CancellationToken cancellationToken)
    {
        if (_services.GetService<Bots>() is not { } bots)
            return;

        var now = _time.GetUtcNow();
        var prices = _services.GetRequiredService<PriceBook>();
        var written = new List<int>();

        foreach (var bot in bots.All)
        {
            if (bot.State.ServerId is not 0 and var server && !_placed.Contains((bot.Key, server)))
            {
                written.AddRange(await PlaceAsync(bot.Key, server, prices, cancellationToken).ConfigureAwait(false));
                _placed.Add((bot.Key, server));
            }

            if (bot.Activity is not { } run)
                continue;

            if (!_runs.TryGetValue(run, out var tracked))
            {
                tracked = new Tracked(new RunRecord
                {
                    AccountId = bot.Key.AccountId,
                    CharacterId = bot.Key.CharacterId,
                    Title = run.Title,
                    Activity = run.Activity.Name,
                    StartedAt = run.StartedAt,
                    Settings = run.Settings,
                });

                foreach (var job in run.StartedWith.Jobs.Values)
                    tracked.Baseline[job.JobId] = (job.Level, job.Experience);

                _runs[run] = tracked;
            }

            if (tracked.IsDone)
                continue;

            var record = tracked.Record;
            var banks = record.Banks;

            var marks = record.Marks.Count;

            Fill(record, bot, run, tracked, now, prices);
            Count(tracked, run, bot.State, now);
            record.LeaderId ??= bots.Groups.MasterOf(bot.Key)?.CharacterId ?? (bots.Groups.FollowersOf(bot.Key).Count > 0 ? bot.Key.CharacterId : null);

            // Looked at every few seconds: where it is seen the most is where it farms, the bank and the ways aside.
            if (bot.State.SubAreaId is { } subArea && !run.IsOver)
            {
                tracked.Seen[subArea] = tracked.Seen.GetValueOrDefault(subArea) + 1;
                record.SubAreaId = tracked.Seen.MaxBy(pair => pair.Value).Key;
            }

            var signature = Signature(record);
            var over = run.IsOver;

            if (record.Id is 0 || over || record.Banks != banks || record.Marks.Count != marks || (signature != tracked.Signature && now - tracked.WrittenAt >= _writeEvery))
            {
                await WriteAsync(record, cancellationToken).ConfigureAwait(false);
                tracked.Signature = signature;
                tracked.WrittenAt = now;
                tracked.IsDone = over;
                written.Add(record.Id);
            }
        }

        if (written.Count > 0)
            await _book.LoadAsync(written, cancellationToken).ConfigureAwait(false);

        // Once every run has its row, which an operation names.
        await _operations.WriteAsync(now, run => _runs.TryGetValue(run, out var tracked) && tracked.Record.Id is not 0 ? tracked.Record.Id : null, cancellationToken).ConfigureAwait(false);
    }

    // The runs kept before D736 say no server: the character's, once it is seen again. The averages of their day, while they are
    // kept, then tell what they were worth.
    private async Task<IReadOnlyList<int>> PlaceAsync(CharacterKey character, int server, PriceBook prices, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var runs = await context.Runs.Where(run => run.AccountId == character.AccountId && run.CharacterId == character.CharacterId && run.ServerId == null && run.Outcome != null).ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var run in runs)
            {
                run.ServerId = server;

                if (run.Prices is null && (DayPrices(run.StoppedAt) ?? DayPrices(run.StartedAt)) is { } averages)
                    (run.Prices, run.ArePricesRebuilt) = (PricesOf(run, averages), true);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return [.. runs.Select(run => run.Id)];
        }

        IReadOnlyDictionary<int, long>? DayPrices(DateTimeOffset at)
        {
            return prices.AveragesOf(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).Date), server);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_period, _time);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                await PollQuietlyAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host stops: what the runs brought since the last look is written below.
        }

        await PollQuietlyAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task PollQuietlyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await PollAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StorageLog.RunsFailed(_log, exception);
        }
    }

    private async Task WriteAsync(RunRecord record, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            if (record.Id is 0)
                context.Runs.Add(record);
            else
                context.Runs.Update(record);

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed class Tracked
    {
        public RunRecord Record { get; }

        public Dictionary<int, (int Level, long Experience)> Baseline { get; } = [];

        public Dictionary<int, int> Seen { get; } = [];

        public Dictionary<RunPhase, TimeSpan> Times { get; } = [];

        public DateTimeOffset LookedAt { get; set; }

        public long? LastMap { get; set; }

        public IReadOnlyList<GameText> Warnings { get; set; } = [];

        public string? Signature { get; set; }

        public DateTimeOffset WrittenAt { get; set; }

        public bool IsDone { get; set; }

        public Tracked(RunRecord record)
        {
            Record = record;
            LookedAt = record.StartedAt;
        }
    }
}
