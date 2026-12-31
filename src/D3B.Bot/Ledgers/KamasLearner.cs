using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using D3B.Bot.Characters;
using D3B.Bot.Network;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;
using Google.Protobuf;

namespace D3B.Bot.Ledgers;

/// <summary>Reads what moves every session's kamas, whoever plays (D741).</summary>
/// <remarks>
/// <para>
/// The server sends the purse's new content, never why it moved. Measured on 51 captures: what moved it comes just before, a request
/// or an event, or just after, a text. What nothing says stays unexplained: a nature is never guessed from an amount.
/// </para>
/// <para>
/// A fight's kamas come with its results alone: the purse shows them at its next change, whatever that is for. They are counted as
/// the fight ends, and expected of the purse from then on. A sale is paid to the bank: only its text tells it.
/// </para>
/// </remarks>
internal sealed class KamasLearner : IGameObserver
{
    private const int SoldText = 65;
    private const int GainedText = 45;
    private const int BoughtText = 252;

    // Between the purse and the text that tells a gain, a few frames of the map may come, not many.
    private const int FramesWaited = 20;

    // The server answers a request in less than a second. Past this, a change of the purse has nothing to do with it.
    private static readonly TimeSpan _answered = TimeSpan.FromSeconds(10);

    private readonly KamasBook _book;
    private readonly Func<CharacterKey, BotActor?> _bots;
    private readonly TimeProvider _time;
    private readonly ConditionalWeakTable<GameSession, Hand> _hands = [];

    // A purchase whose connection closed before its answer: the purse of the next one tells whether it was made.
    private readonly ConcurrentDictionary<CharacterKey, Cause> _cut = new();

    /// <summary>Initializes a new instance of the <see cref="KamasLearner"/> class.</summary>
    /// <param name="book">Where the operations are noted.</param>
    /// <param name="bots">Finds a character's bot, which knows its run and its bags.</param>
    /// <param name="time">The bots' clock.</param>
    public KamasLearner(KamasBook book, Func<CharacterKey, BotActor?> bots, TimeProvider time)
    {
        _book = book;
        _bots = bots;
        _time = time;
    }

    public void OnSessionStarted(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var hand = _hands.GetValue(session, Began);

        session.Closed.Register(() => Close(hand));
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (!frame.IsRead)
            return;

        var hand = _hands.GetValue(session, Began);

        lock (hand)
        {
            if (direction is RelayDirection.FromClient)
                Ask(hand, frame.Content!);
            else
                Answer(session, hand, frame.Content!);
        }
    }

    public void OnSent(GameSession session, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (!frame.IsRead)
            return;

        var hand = _hands.GetValue(session, Began);

        lock (hand)
            Ask(hand, frame.Content!);
    }

    private static long Number(string text)
    {
        return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    private static void Wait(Hand hand, KamasOperation operation)
    {
        (hand.Waiting, hand.Waited) = (operation, 0);
    }

    private Hand Began(GameSession session)
    {
        return new Hand(string.Create(CultureInfo.InvariantCulture, $"{_time.GetUtcNow().UtcTicks:x}-{session.Id}"));
    }

    private void Ask(Hand hand, IMessage request)
    {
        var now = _time.GetUtcNow();

        hand.Cause = request switch
        {
            AuctionSellRequest sold => new Cause(KamasNature.SaleTax, now) { ItemId = StackOf(hand, sold.Uid), Quantity = sold.Quantity },
            AuctionBuyRequest bought => new Cause(KamasNature.Purchase, now) { ItemId = hand.Offers.TryGetValue(bought.Uid, out var item) ? item : null, Quantity = bought.Quantity, Price = bought.Price },
            ExchangeKamasRequest when hand.PartnerId is null => new Cause(KamasNature.Storage, now),
            TeleportRequest or InteractiveUseRequest => new Cause(KamasNature.Travel, now) { IsSeen = false },
            NpcDialogReplyRequest => new Cause(KamasNature.Npc, now) { IsSeen = false },
            _ => hand.Cause,
        };
    }

    private int? StackOf(Hand hand, int uid)
    {
        return hand.Character is { } key && _bots(key)?.State is { } state ? state.Sourced.GetValueOrDefault(uid)?.Stack.ItemId ?? state.Inventory.GetValueOrDefault(uid)?.ItemId : null;
    }

    private void Answer(GameSession session, Hand hand, IMessage message)
    {
        if (hand.Waiting is not null && ++hand.Waited > FramesWaited)
            Settle(hand);

        switch (message)
        {
            case CharacterSelectionEvent { Success.Character: { } character } when session.Account is { } account:
                Settle(hand);
                (hand.Character, hand.ServerId, hand.Purse) = (new CharacterKey(account.Id, character.Id), account.ServerId, null);
                break;
            case AuctionOffersEvent offers:
                hand.Offers.Clear();

                foreach (var offer in offers.Offers)
                    hand.Offers[offer.Uid] = offers.ItemId;

                break;
            case QuestFinishedEvent:
                hand.Cause = new Cause(KamasNature.Quest, _time.GetUtcNow());
                break;
            case ExchangeRequestedEvent { Type: ExchangeType.Player } asked when hand.Character is { } self:
                hand.PartnerId = asked.SourceId == self.CharacterId ? asked.TargetId : asked.SourceId;
                break;
            case AuctionHouseOpenedEvent:
                hand.IsSelling = false;
                break;
            case AuctionSaleOpenedEvent:
                hand.IsSelling = true;
                break;
            case ExchangeLeaveEvent:
                (hand.PartnerId, hand.IsSelling) = (null, false);
                break;

            // Refused: the purse does not move, and the next connection's owes it nothing.
            case AuctionBoughtEvent { IsBought: false } or TextInformationEvent { Type: TextInformationType.Error } when hand.Cause is { Nature: KamasNature.Purchase }:
                hand.Cause = null;
                break;
            case FightEndEvent end:
                CountFight(hand, end);
                break;
            case TextInformationEvent { Type: TextInformationType.Message, TextId: SoldText, Parameters: [var kamas, var item, _, var quantity] } when Number(kamas) > 0:
                Note(hand, KamasNature.Sale, Number(kamas), null, null, operation => operation with { ItemId = (int)Number(item), Quantity = Number(quantity) });
                break;
            case TextInformationEvent { Type: TextInformationType.Message, TextId: GainedText, Parameters: [var gained] } when hand.Waiting is { Nature: KamasNature.Unexplained } waiting && Number(gained) == waiting.Amount:
                hand.Waiting = waiting with { Nature = KamasNature.Reward };
                Settle(hand);
                break;
            case TextInformationEvent { Type: TextInformationType.Message, TextId: BoughtText, Parameters: [var item, ..] } when hand.Waiting is { Nature: KamasNature.Purchase } waiting:
                hand.Waiting = waiting with { ItemId = (int)Number(item) };
                Settle(hand);
                break;
            case AuctionHistoryEvent history:
                Recall(hand, history);
                break;
            case KamasUpdateEvent purse:
                Read(hand, purse.Kamas);
                break;
            case InventoryContentEvent bags:
                Read(hand, bags.Kamas);
                break;
        }
    }

    // The game's last sales, those made while D3B was closed among them: whoever keeps them tells which are new.
    private void Recall(Hand hand, AuctionHistoryEvent history)
    {
        if (hand.Character is not { } self)
            return;

        var alike = new Dictionary<string, int>();

        foreach (var entry in history.Entries)
        {
            if (entry.Item is not { } item || !DateTimeOffset.TryParse(entry.HappenedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at))
                continue;

            var key = string.Create(CultureInfo.InvariantCulture, $"{KamasOperation.RecalledPrefix}{self.AccountId}-{at.UtcTicks:x}-{entry.HouseId}-{item.ItemId}-{item.Quantity}-{entry.Price}-{(int)entry.Kind}");
            var same = alike[key] = alike.GetValueOrDefault(key) + 1;
            var isSold = entry.Kind is AuctionHistoryKind.Sold;

            _book.Note(new KamasOperation(same is 1 ? key : $"{key}-{same}", at, self, hand.ServerId, isSold ? KamasNature.Sale : KamasNature.Unsold, isSold ? entry.Price : 0)
            {
                ItemId = item.ItemId,
                Quantity = item.Quantity,
            });
        }
    }

    private void CountFight(Hand hand, FightEndEvent end)
    {
        if (hand.Character is not { } self || end.Results.FirstOrDefault(result => result.Fighter?.FighterId == self.CharacterId)?.Loot is not { Kamas: > 0 } loot)
            return;

        Settle(hand);

        // Before the purse was ever read, it will come with them.
        if (hand.Purse is { } purse)
            hand.Purse = purse + loot.Kamas;

        Note(hand, KamasNature.Fight, loot.Kamas, hand.Purse, null, operation => operation with { Quantity = 1 });
    }

    private void Read(Hand hand, long kamas)
    {
        if (hand.Character is not { } self)
            return;

        Settle(hand);

        if (hand.Purse is not { } expected)
        {
            Open(hand, self, kamas);

            return;
        }

        hand.Purse = kamas;

        if (kamas == expected)
            return;

        var moved = kamas - expected;

        if (hand.PartnerId is { } partner)
        {
            Note(hand, KamasNature.Exchange, moved, kamas, null, operation => operation with { PartnerId = partner });

            return;
        }

        var cause = Moves(hand, moved);

        if (cause is not null)
        {
            // Quests and requests move the purse once.
            hand.Cause = null;
            Wait(hand, Operation(hand, self, cause.Nature, moved, kamas) with { ItemId = cause.ItemId, Quantity = cause.Quantity, IsSeen = cause.IsSeen });

            // The text of a purchase names its item, which an offer opened before D3B saw it does not.
            if (cause is not { Nature: KamasNature.Purchase, ItemId: null })
                Settle(hand);
        }

        // Measured: a lot's price changed by hand, whose request is not read yet, pays its tax with the house open to sell.
        else if (hand.IsSelling && moved < 0)
        {
            Note(hand, KamasNature.SaleTax, moved, kamas, null, operation => operation with { IsSeen = false });
        }
        else
        {
            Wait(hand, Operation(hand, self, KamasNature.Unexplained, moved, kamas));
        }
    }

    // The first purse of a connection: what moved since the last one was not seen.
    private void Open(Hand hand, CharacterKey self, long kamas)
    {
        hand.Purse = kamas;

        var cut = _cut.TryRemove(self, out var purchase) ? purchase : null;

        if (_book.PurseOf(self) is not { } last)
            Note(hand, KamasNature.Opening, 0, kamas, null);
        else if (cut is not null && last - kamas == cut.Price)
            Note(hand, KamasNature.Purchase, -cut.Price, kamas, cut with { IsSeen = false });
        else if (kamas != last)
            Note(hand, KamasNature.Away, kamas - last, kamas, null);
    }

    private Cause? Moves(Hand hand, long moved)
    {
        return hand.Cause switch
        {
            // Its price tells it, however late the answer.
            { Nature: KamasNature.Purchase } bought => moved == -bought.Price ? bought : null,
            { } late when _time.GetUtcNow() - late.At > _answered => null,
            { Nature: KamasNature.Storage } storage => storage,
            { Nature: KamasNature.Quest } quest => moved > 0 ? quest : null,
            { } paid => moved < 0 ? paid : null,
            _ => null,
        };
    }

    private void Settle(Hand hand)
    {
        if (hand.Waiting is not { } waiting)
            return;

        hand.Waiting = null;
        Keep(waiting);
    }

    private void Close(Hand hand)
    {
        lock (hand)
        {
            Settle(hand);

            if (hand is { Character: { } self, Cause: { Nature: KamasNature.Purchase } bought })
                _cut[self] = bought;
        }
    }

    private void Note(Hand hand, KamasNature nature, long amount, long? purse, Cause? cause, Func<KamasOperation, KamasOperation>? more = null)
    {
        if (hand.Character is not { } self)
            return;

        var operation = Operation(hand, self, nature, amount, purse);

        if (cause is not null)
            operation = operation with { ItemId = cause.ItemId, Quantity = cause.Quantity, IsSeen = cause.IsSeen };

        Keep(more?.Invoke(operation) ?? operation);
    }

    private void Keep(KamasOperation operation)
    {
        // A sale pays what was farmed before, and an exchange or a purchase only changes what is held.
        if (operation.Nature is KamasNature.Quest or KamasNature.Reward or KamasNature.SaleTax or KamasNature.Travel or KamasNature.Npc)
            operation.Run?.Move(operation.Amount);

        _book.Note(operation);
    }

    private KamasOperation Operation(Hand hand, CharacterKey self, KamasNature nature, long amount, long? purse)
    {
        return new KamasOperation(string.Create(CultureInfo.InvariantCulture, $"{hand.Id}-{++hand.Noted}"), _time.GetUtcNow(), self, hand.ServerId, nature, amount)
        {
            Purse = purse,
            Run = _bots(self)?.Activity is { IsOver: false } run ? run : null,
        };
    }

    // What may move the purse next.
    private sealed record Cause(KamasNature Nature, DateTimeOffset At)
    {
        public int? ItemId { get; init; }

        public long Quantity { get; init; }

        public long Price { get; init; }

        public bool IsSeen { get; init; } = true;
    }

    private sealed class Hand
    {
        public string Id { get; }

        public int Noted { get; set; }

        public CharacterKey? Character { get; set; }

        public int ServerId { get; set; }

        // The purse, the fights since it was last sent counted in.
        public long? Purse { get; set; }

        public Dictionary<int, int> Offers { get; } = [];

        public long? PartnerId { get; set; }

        public Cause? Cause { get; set; }

        public bool IsSelling { get; set; }

        // Not told whole yet: the text of the frames that follow may.
        public KamasOperation? Waiting { get; set; }

        public int Waited { get; set; }

        public Hand(string id)
        {
            Id = id;
        }
    }
}
