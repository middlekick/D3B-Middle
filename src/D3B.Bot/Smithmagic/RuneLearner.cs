using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using D3B.Bot.Network;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Items;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;
using Microsoft.Extensions.Logging;

namespace D3B.Bot.Smithmagic;

/// <summary>Notes every rune any session puts on an item, whoever puts it (D815).</summary>
/// <remarks>
/// The workshop answers each rune as it answers a craft, with the item and its lines: what the item had before is followed from
/// the bags. One answer is one rune, the last kind that left the bags. No capture holds one yet (M-13): an answer whose item was
/// not known is logged, never guessed.
/// </remarks>
internal sealed partial class RuneLearner : IGameObserver
{
    private readonly RuneLog _runes;
    private readonly PriceBook _prices;
    private readonly Lazy<GameTables> _tables;
    private readonly Lazy<HashSet<int>> _jobs;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly ConditionalWeakTable<GameSession, Bench> _benches = [];

    /// <summary>Initializes a new instance of the <see cref="RuneLearner"/> class.</summary>
    /// <param name="runes">Where they are noted.</param>
    /// <param name="prices">The prices.</param>
    /// <param name="tables">Gets the pack's tables, read as the first thing is made.</param>
    /// <param name="time">The bots' clock.</param>
    /// <param name="log">The log.</param>
    public RuneLearner(RuneLog runes, PriceBook prices, Func<GameTables> tables, TimeProvider time, ILogger<RuneLearner> log)
    {
        _runes = runes;
        _prices = prices;
        _tables = new Lazy<GameTables>(tables);
        _jobs = new Lazy<HashSet<int>>(() => [.. _tables.Value.Items.Types.ToArray().Select(type => type.SmithmagicJobId).Where(job => job is not 0)]);
        _time = time;
        _log = log;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Rune {Rune} put on item {Item}: {Result}, pool {Pool}, power {Power}")]
    private static partial void LogPut(ILogger logger, int rune, int item, CraftResult result, int pool, float power);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A rune was put on item {Item}, whose lines before are not known: not noted")]
    private static partial void LogNotRead(ILogger logger, int item);

    private static ImmutableSortedDictionary<int, int> LinesOf(ObjectItem item)
    {
        return item.Effects.Where(effect => effect.Value is not 0).DistinctBy(effect => effect.EffectId).ToImmutableSortedDictionary(effect => effect.EffectId, effect => effect.Value);
    }

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (direction is not RelayDirection.FromServer || !frame.IsRead)
            return;

        var bench = _benches.GetOrCreateValue(session);

        switch (frame.Content)
        {
            case InventoryContentEvent content:
                bench.Items.Clear();

                foreach (var held in content.Objects)
                {
                    if (held.Item is { } item)
                        bench.Items[item.Uid] = (item, item.Quantity);
                }

                break;
            case ObjectAddedEvent { Object.Item: { } added }:
                Put(bench, added);
                break;
            case ObjectsAddedEvent several:
                foreach (var added in several.Objects)
                {
                    if (added.Item is { } item)
                        Put(bench, item);
                }

                break;
            case ObjectQuantityEvent { Object: { } changed }:
                Count(bench, changed.Uid, changed.Quantity);
                break;
            case ObjectDeletedEvent deleted:
                Count(bench, deleted.Uid, 0);
                break;
            case ObjectsDeletedEvent deleted:
                foreach (var uid in deleted.Uids)
                    Count(bench, uid, 0);

                break;
            case CraftStartedEvent started:
                (bench.Skill, bench.RuneId) = (started.HasSkillId ? started.SkillId : null, 0);
                break;
            case ExchangeLeaveEvent:
                (bench.Skill, bench.RuneId) = (null, 0);
                break;
            case CraftResultEvent { Crafted.Item: { } made } result:
                Read(session, bench, result, made);
                break;
        }
    }

    // A stack seen again holds what it says now: its lines too.
    private void Put(Bench bench, ObjectItem item)
    {
        Count(bench, item.Uid, item.Quantity);
        bench.Items[item.Uid] = (item, item.Quantity);
    }

    private void Count(Bench bench, int uid, int quantity)
    {
        if (!bench.Items.TryGetValue(uid, out var held))
            return;

        // What left the bags stays known: an item on the bench may come back with other lines.
        bench.Items[uid] = (held.Item, quantity);

        if (quantity < held.Quantity && _tables.Value.Items.TryGetItem(held.Item.ItemId, out var item) && item.TypeId is ItemType.SmithmagicRune)
            bench.RuneId = held.Item.ItemId;
    }

    private void Read(GameSession session, Bench bench, CraftResultEvent result, ObjectItem made)
    {
        var isKnown = bench.Items.TryGetValue(made.Uid, out var held);
        var tables = _tables.Value;

        // A craft is answered the same way: the workshop's job tells, else that the item was there before and a rune left.
        var isSmithmagic = bench.Skill is { } skill ? tables.Jobs.TryGetSkill(skill, out var known) && _jobs.Value.Contains(known.JobId) : isKnown && bench.RuneId is not 0;

        if (!isKnown && isSmithmagic)
            held = bench.Items.Values.LastOrDefault(item => item.Item.ItemId == made.ItemId);

        bench.Items[made.Uid] = (made, made.Quantity);

        if (!isSmithmagic || result.Result is CraftResult.Impossible or CraftResult.Forbidden)
            return;

        if (held.Item is not { } before)
        {
            LogNotRead(_log, made.ItemId);

            return;
        }

        var server = session.Account?.ServerId ?? 0;

        LogPut(_log, bench.RuneId, made.ItemId, result.Result, (int)result.Crafted.Pool, result.Crafted.Power);
        _runes.Note(new RuneAttempt(server, made.ItemId, made.Uid, bench.RuneId, _time.GetUtcNow(), LinesOf(before), LinesOf(made), _prices.For(server).Prices.GetValueOrDefault(bench.RuneId))
        {
            Pool = (int)result.Crafted.Pool,
            Power = result.Crafted.Power,
        });
    }

    // What a session's bags held, and what is at work. Read and written from the server's read loop only.
    private sealed class Bench
    {
        public Dictionary<int, (ObjectItem Item, int Quantity)> Items { get; } = [];

        // The skill of the workshop open, when the server said one opened.
        public int? Skill { get; set; }

        // The last rune that left the bags since.
        public int RuneId { get; set; }
    }
}
