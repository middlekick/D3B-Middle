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

/// <summary>Notes every item any session crushes, whoever crushes it (D718).</summary>
/// <remarks>
/// The server names the item by its stack, which has left the bags by then: what the bags hold is followed here, what left them
/// too until the crusher closes. The runes that came in say how to read the answer (<see cref="CrushReader"/>), so an answer
/// waits for them: until the bags' weight, which ends each change of them, or until the crusher closes.
/// </remarks>
internal sealed partial class CrushLearner : IGameObserver
{
    private readonly CrushBook _book;
    private readonly PriceBook _prices;
    private readonly Lazy<(GameTables Tables, RuneBook Runes)> _data;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly ConditionalWeakTable<GameSession, Bags> _bags = [];

    private readonly Lock _lock = new();

    // What the server's coefficient counts for, once the runes told it: the same for every item and session.
    private double? _scale;

    /// <summary>Initializes a new instance of the <see cref="CrushLearner"/> class.</summary>
    /// <param name="book">Where they are noted.</param>
    /// <param name="prices">The prices.</param>
    /// <param name="tables">Gets the pack's tables, read as the first item is crushed.</param>
    /// <param name="time">The bots' clock.</param>
    /// <param name="log">The log.</param>
    public CrushLearner(CrushBook book, PriceBook prices, Func<GameTables> tables, TimeProvider time, ILogger<CrushLearner> log)
    {
        _book = book;
        _prices = prices;
        _data = new Lazy<(GameTables, RuneBook)>(() => (tables(), new RuneBook(tables())));
        _time = time;
        _log = log;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Crushed item {Item}: the server said {Least} to {Most}, runes {Runes}, read as {Percent} %")]
    private static partial void LogCrushed(ILogger logger, int item, float least, float most, string runes, double? percent);

    [LoggerMessage(Level = LogLevel.Warning, Message = "An item was crushed and its answer could not be read: item {Item}, runes {Runes}")]
    private static partial void LogNotRead(ILogger logger, int? item, string runes);

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (direction is not RelayDirection.FromServer || !frame.IsRead)
            return;

        var bags = _bags.GetOrCreateValue(session);

        switch (frame.Content)
        {
            case InventoryContentEvent content:
                Settle(session, bags);
                bags.Fill(content.Objects);
                break;
            case ObjectAddedEvent { Object.Item: { } added }:
                bags.Put(added);
                break;
            case ObjectsAddedEvent several:
                foreach (var added in several.Objects)
                {
                    if (added.Item is { } item)
                        bags.Put(item);
                }

                break;
            case ObjectQuantityEvent { Object: { } changed }:
                bags.Count(changed.Uid, changed.Quantity);
                break;
            case ObjectDeletedEvent deleted:
                bags.Count(deleted.Uid, 0);
                break;
            case ObjectsDeletedEvent deleted:
                foreach (var uid in deleted.Uids)
                    bags.Count(uid, 0);

                break;
            case CrushResultEvent result:
                Settle(session, bags);
                bags.Waiting = (result, _time.GetLocalNow());

                // The bags may have changed before the answer, as a craft's do.
                if (result.Items.All(item => bags.Spent.ContainsKey(item.Uid)) && bags.Gained.Count > 0)
                    Settle(session, bags);

                break;
            case InventoryWeightEvent when bags.Waiting is not null:
                Settle(session, bags);
                break;
            case ExchangeLeaveEvent:
                Settle(session, bags);
                bags.Close();
                break;
        }
    }

    private void Settle(GameSession session, Bags bags)
    {
        if (bags.Waiting is not { } waiting)
            return;

        bags.Waiting = null;

        var (tables, runeBook) = _data.Value;
        var given = waiting.Result.Items.SelectMany(item => item.Runes).Select(Numbers).ToList();
        var order = CrushReader.Order(given, id => tables.Items.TryGetItem(id, out var rune) && rune.TypeId is ItemType.SmithmagicRune, bags.Gained);
        var prices = _prices.For(session.Account?.ServerId ?? 0).Prices;

        foreach (var item in waiting.Result.Items)
        {
            var said = string.Join(' ', item.Runes.Select(rune => string.Join('/', Numbers(rune))));
            var known = bags.Known.GetValueOrDefault(item.Uid);

            if (order is not { } at || known is null || !tables.Items.TryGetItem(known.ItemId, out var data))
            {
                LogNotRead(_log, known?.ItemId, said);

                continue;
            }

            var count = Math.Max(1, bags.Spent.GetValueOrDefault(item.Uid, 1));
            var lines = known.Effects.Where(effect => effect.Value is not 0).DistinctBy(effect => effect.EffectId).ToImmutableSortedDictionary(effect => effect.EffectId, effect => effect.Value);
            var runes = item.Runes.Select(Numbers).GroupBy(rune => rune[at.Id]).ToImmutableSortedDictionary(group => group.Key, group => group.Sum(rune => rune[at.Count]));
            var middle = (item.LeastBonus + item.MostBonus) / 2.0;

            var share = runeBook.ShareOf(known.ItemId, lines, count, runes);
            double? scale;

            lock (_lock)
                scale = _scale = CrushReader.Scale(middle, share) ?? _scale;

            var crush = new Crush(
                session.Account?.ServerId ?? 0,
                known.ItemId,
                data.Level,
                waiting.At,
                count,
                lines,
                middle > 0 ? item.LeastBonus * scale : null,
                middle > 0 ? item.MostBonus * scale : null,
                runes,
                runes.Sum(rune => rune.Value * prices.GetValueOrDefault(rune.Key)),
                count * prices.GetValueOrDefault(known.ItemId));

            LogCrushed(_log, crush.ItemId, item.LeastBonus, item.MostBonus, said, crush.Percent);
            _book.Note(crush);
        }

        bags.Forget(waiting.Result.Items.Select(item => item.Uid));
    }

    private static int[] Numbers(CrushResultEvent.Types.CrushedItem.Types.CrushedRune rune)
    {
        return [rune.Value1, rune.Value2, rune.Value3];
    }

    // What a session's bags hold, and what came and went since the crusher opened. Read and written from the server's read loop only.
    private sealed class Bags
    {
        private readonly Dictionary<int, int> _quantities = [];

        // Every stack held since the crusher opened, those gone too.
        public Dictionary<int, ObjectItem> Known { get; } = [];

        // How many left, by stack.
        public Dictionary<int, int> Spent { get; } = [];

        // How many came, by item.
        public Dictionary<int, int> Gained { get; } = [];

        public (CrushResultEvent Result, DateTimeOffset At)? Waiting { get; set; }

        public void Fill(IEnumerable<InventoryObject> objects)
        {
            _quantities.Clear();
            Known.Clear();

            foreach (var held in objects)
            {
                if (held.Item is { } item)
                    (Known[item.Uid], _quantities[item.Uid]) = (item, item.Quantity);
            }

            Close();
        }

        public void Put(ObjectItem item)
        {
            Known[item.Uid] = item;
            Count(item.Uid, item.Quantity);
        }

        public void Count(int uid, int quantity)
        {
            var more = quantity - _quantities.GetValueOrDefault(uid);

            _quantities[uid] = quantity;

            if (more < 0)
                Spent[uid] = Spent.GetValueOrDefault(uid) - more;
            else if (more > 0 && !Spent.Remove(uid) && Known.TryGetValue(uid, out var item))
                Gained[item.ItemId] = Gained.GetValueOrDefault(item.ItemId) + more;
        }

        public void Forget(IEnumerable<int> uids)
        {
            foreach (var uid in uids)
                Spent.Remove(uid);

            Gained.Clear();
        }

        public void Close()
        {
            foreach (var (uid, quantity) in _quantities.Where(held => held.Value <= 0).ToList())
            {
                _quantities.Remove(uid);
                Known.Remove(uid);
            }

            Spent.Clear();
            Gained.Clear();
        }
    }
}
