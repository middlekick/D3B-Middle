using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Network;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;

namespace D3B.Bot.Stocks;

/// <summary>Notes what any session's storages hold and what it has on sale, whoever opens them (D746, D747).</summary>
/// <remarks>
/// <para>
/// Measured on 52 captures: the exchange of type 15 is the bank, 18 the haven bag's chest, 21 the guild's. An auction house or a
/// workshop may list the bank's and the haven bag's objects beside the bags', each stack saying how many are where; that list
/// says nothing of a place it holds no object of. The bank's list so read and the bank's own held the same 552 stacks.
/// </para>
/// <para>
/// A lot sold while its house is open is said gone by its id, just before the text of the sale; one sold otherwise is said by the
/// text alone, by its item, its quantity and its price.
/// </para>
/// </remarks>
internal sealed class StockLearner : IGameObserver
{
    private const int SoldText = 65;

    private readonly StockBook _book;
    private readonly KamasBook? _kamas;
    private readonly TimeProvider _time;
    private readonly ConditionalWeakTable<GameSession, Window> _windows = [];

    /// <summary>Initializes a new instance of the <see cref="StockLearner"/> class.</summary>
    /// <param name="book">Where they are noted.</param>
    /// <param name="time">The bots' clock.</param>
    /// <param name="kamas">Where the lots come back unsold are noted.</param>
    public StockLearner(StockBook book, TimeProvider time, KamasBook? kamas = null)
    {
        _book = book;
        _time = time;
        _kamas = kamas;
    }

    private static StockPlace? PlaceOf(ExchangeType type)
    {
        return type switch
        {
            ExchangeType.Storage => StockPlace.Bank,
            ExchangeType.HavenBag => StockPlace.HavenBag,
            ExchangeType.GuildChest => StockPlace.GuildChest,
            _ => null,
        };
    }

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (!frame.IsRead || direction is not RelayDirection.FromServer || session.Account is not { } account)
            return;

        var window = _windows.GetOrCreateValue(session);

        Storage(window, account, frame.Content!);
        Sources(window, account, frame.Content!);
        Lots(window, account, frame.Content!);
    }

    private void Storage(Window window, GameAccount account, Google.Protobuf.IMessage message)
    {
        switch (message)
        {
            case ExchangeStartedWithStorageEvent opened:
                (window.Place, window.Stored) = (PlaceOf(opened.Type), null);
                break;
            case ExchangeStartedWithTabbedStorageEvent opened:
                (window.Place, window.Stored) = (PlaceOf(opened.Type), null);
                break;
            case StorageContentEvent content when window.Place is not null:
                window.Stored = content.Objects.Where(stack => stack.Item is not null).ToDictionary(stack => stack.Item.Uid, stack => (stack.Item.ItemId, (long)stack.Item.Quantity));
                window.Kamas = content.Kamas;
                Write(window, account);
                break;
            case StorageObjectUpdateEvent { Object.Item: { } changed } when window.Stored is { } stored:
                stored[changed.Uid] = (changed.ItemId, changed.Quantity);
                Write(window, account);
                break;
            case StorageObjectsUpdateEvent changed when window.Stored is { } stored:
                foreach (var stack in changed.Objects.Where(stack => stack.Item is not null))
                    stored[stack.Item.Uid] = (stack.Item.ItemId, stack.Item.Quantity);

                Write(window, account);
                break;
            case StorageObjectRemovedEvent removed:
                window.Stored?.Remove(removed.Uid);
                Write(window, account);
                break;
            case StorageObjectsRemovedEvent removed when window.Stored is { } stored:
                foreach (var uid in removed.Uids)
                    stored.Remove(uid);

                Write(window, account);
                break;
            case StorageKamasUpdateEvent kamas:
                window.Kamas = kamas.Kamas;
                Write(window, account);
                break;
            case ExchangeLeaveEvent:
                (window.Place, window.Stored) = (null, null);
                break;
        }
    }

    private void Write(Window window, GameAccount account)
    {
        if (window is { Place: { } place, Stored: { } stored })
            _book.Hold(new KnownStock(new StockKey(place, account.Id, account.ServerId), Summed(stored.Values), window.Kamas, _time.GetUtcNow()));
    }

    private static FrozenDictionary<int, long> Summed(IEnumerable<(int ItemId, long Quantity)> stacks)
    {
        return stacks.Where(stack => stack.Quantity > 0).GroupBy(stack => stack.ItemId).ToFrozenDictionary(group => group.Key, group => group.Sum(stack => stack.Quantity));
    }

    private void Sources(Window window, GameAccount account, Google.Protobuf.IMessage message)
    {
        switch (message)
        {
            case InventoryContentEvent content:
                window.Sourced = content.Objects.Where(stack => stack.Item?.Sources.Any(place => place.Source is not InventorySource.Bags) is true).ToDictionary(stack => stack.Item.Uid, stack => (stack.Item.ItemId, Spread(stack.Item.Sources)));
                window.Listed = [.. window.Sourced.Values.SelectMany(stack => stack.Places.Keys).Where(place => place is InventorySource.Bank or InventorySource.HavenBag)];
                WriteSources(window, account);
                break;
            case ObjectQuantityEvent { Object: { } changed } quantity when quantity.Sources.Count > 0 && window.Sourced.TryGetValue(changed.Uid, out var stack):
                window.Sourced[changed.Uid] = (stack.ItemId, Spread(quantity.Sources));
                WriteSources(window, account);
                break;
            case ObjectDeletedEvent deleted when window.Sourced.Remove(deleted.Uid):
                WriteSources(window, account);
                break;
            case ObjectsDeletedEvent deleted when window.Sourced.Count > 0:
                foreach (var uid in deleted.Uids)
                    window.Sourced.Remove(uid);

                WriteSources(window, account);
                break;
            case ExchangeLeaveEvent:
                (window.Listed, window.Sourced) = ([], []);
                break;
        }
    }

    private static Dictionary<InventorySource, long> Spread(IEnumerable<SourcedQuantity> sources)
    {
        return sources.GroupBy(place => place.Source).ToDictionary(group => group.Key, group => group.Sum(place => (long)place.Quantity));
    }

    private void WriteSources(Window window, GameAccount account)
    {
        foreach (var source in window.Listed)
        {
            var place = source is InventorySource.Bank ? StockPlace.Bank : StockPlace.HavenBag;

            _book.Hold(new KnownStock(new StockKey(place, account.Id, account.ServerId), Summed(window.Sourced.Values.Select(stack => (stack.ItemId, stack.Places.GetValueOrDefault(source)))), null, _time.GetUtcNow()));
        }
    }

    private void Lots(Window window, GameAccount account, Google.Protobuf.IMessage message)
    {
        var now = _time.GetUtcNow();

        switch (message)
        {
            case CharacterSelectionEvent { Success.Character: { } character }:
                window.CharacterId = character.Id;
                break;
            case AuctionSaleOpenedEvent { House: { } house } opened:
                window.HouseId = house.Id;
                Return(window, account, house.Id, [.. opened.Lots.Where(lot => lot.Item is not null).Select(lot => lot.Item.Uid)]);
                _book.List(account.Id, house.Id, [.. opened.Lots.Where(lot => lot.Item is not null).Select(lot => LotOf(lot.Item, lot.Price, lot.SecondsLeft))]);
                break;
            case AuctionLotAddedEvent { Item: { } item } added when window.HouseId is not null:
                _book.Put(LotOf(item, added.Price, added.SecondsLeft));
                break;
            case AuctionLotsRepricedEvent repriced:
                foreach (var lot in repriced.Lots)
                {
                    if (_book.Take(account.Id, lot.FormerUid) is { } former)
                        _book.Put(former with { Uid = lot.Uid, Price = lot.Price, EndsAt = now.AddSeconds(lot.SecondsLeft), SeenAt = now });
                }

                break;
            case AuctionLotGoneEvent gone:
                window.Gone = _book.Take(account.Id, gone.Uid);
                break;
            case TextInformationEvent { Type: TextInformationType.Message, TextId: SoldText, Parameters: [var kamas, var item, _, var quantity] } when long.TryParse(kamas, out var paid) && int.TryParse(item, out var itemId) && int.TryParse(quantity, out var count):
                Sold(window, account, itemId, count, paid);
                break;
            case ExchangeLeaveEvent:
                (window.HouseId, window.Gone) = (null, null);
                break;
        }

        KnownLot LotOf(AuctionLotItem item, long price, long seconds)
        {
            return new KnownLot(account.Id, item.Uid, account.ServerId, window.HouseId ?? 0, item.ItemId, item.Quantity, price, now.AddSeconds(seconds), now);
        }
    }

    // No text told them sold and their time is over: they came back. Deduced, no capture holds one.
    private void Return(Window window, GameAccount account, int houseId, HashSet<int> listed)
    {
        var now = _time.GetUtcNow();

        foreach (var lot in _book.Lots.Values.Where(lot => lot.AccountId == account.Id && lot.HouseId == houseId && lot.EndsAt <= now && !listed.Contains(lot.Uid)))
        {
            _kamas?.Note(new KamasOperation(string.Create(CultureInfo.InvariantCulture, $"unsold-{account.Id}-{lot.Uid}"), lot.EndsAt, new CharacterKey(account.Id, window.CharacterId), lot.ServerId, KamasNature.Unsold, 0)
            {
                ItemId = lot.ItemId,
                Quantity = lot.Quantity,
                IsSeen = false,
            });
        }
    }

    private void Sold(Window window, GameAccount account, int itemId, int quantity, long paid)
    {
        _book.Pay(new StockKey(StockPlace.Bank, account.Id, account.ServerId), paid);

        if (window.Gone is { } gone && gone.ItemId == itemId && gone.Quantity == quantity && gone.Price == paid)
        {
            window.Gone = null;

            return;
        }

        // The oldest of those alike goes first: so read, 36 lists of 38 matched the next one shown, against 28 with the latest.
        if (_book.Lots.Values.Where(lot => lot.AccountId == account.Id && lot.ItemId == itemId && lot.Quantity == quantity && lot.Price == paid).MinBy(lot => lot.EndsAt) is { } sold)
            _book.Take(account.Id, sold.Uid);
    }

    private sealed class Window
    {
        public long CharacterId { get; set; }

        public StockPlace? Place { get; set; }

        public Dictionary<int, (int ItemId, long Quantity)>? Stored { get; set; }

        public long Kamas { get; set; }

        public Dictionary<int, (int ItemId, Dictionary<InventorySource, long> Places)> Sourced { get; set; } = [];

        public HashSet<InventorySource> Listed { get; set; } = [];

        public int? HouseId { get; set; }

        public KnownLot? Gone { get; set; }
    }
}
