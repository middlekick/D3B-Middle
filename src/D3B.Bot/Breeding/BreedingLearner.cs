using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using D3B.Bot.Network;
using D3B.Data.Mounts;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;
using GameMount = D3B.Protocol.Game.Mount;

namespace D3B.Bot.Breeding;

/// <summary>Notes the mounts of any session's stable and paddocks as they are opened, whoever opens them, and those that are items of its bags and bank (D723).</summary>
/// <remarks>
/// <para>
/// A mount that is an item says itself by its effects, read on the owner's fifty: 3829 its sex, 3831 its serenity, 3833 to 3835
/// its three gauges, and one of 3830, "Fertile" in the client's texts, 3832 or 3836. The client leaves the last two unnamed; they
/// are taken for sterile and senile by their order, and never come together. Which of the three gauges is which is not known.
/// </para>
/// <para>
/// The answer that shows a paddock does not say which: the request or the event of the element used does, and which of the two
/// comes first is not measured, so a paddock shown before its number is known waits for it.
/// </para>
/// </remarks>
internal sealed class BreedingLearner : IGameObserver
{
    private const int Sex = 3_829;
    private const int Fertile = 3_830;
    private const int Serenity = 3_831;
    private const int Sterile = 3_832;
    private const int FirstGauge = 3_833;

    private readonly BreedingBook _book;
    private readonly TimeProvider _time;
    private readonly Lazy<FrozenDictionary<int, int>> _items;
    private readonly ConditionalWeakTable<GameSession, Window> _windows = [];

    /// <summary>Initializes a new instance of the <see cref="BreedingLearner"/> class.</summary>
    /// <param name="book">Where they are noted.</param>
    /// <param name="time">The bots' clock.</param>
    /// <param name="mounts">The client's mounts, once the pack is read, whose ride's id the stable names them by (D730).</param>
    public BreedingLearner(BreedingBook book, TimeProvider time, Func<MountCatalog> mounts)
    {
        _book = book;
        _time = time;
        _items = new Lazy<FrozenDictionary<int, int>>(() => mounts().Mounts.ToArray().ToFrozenDictionary(mount => mount.RideId, mount => mount.ItemId));
    }

    private IEnumerable<OwnedMount> Read(IEnumerable<KeyValuePair<string, GameMount>> mounts)
    {
        return mounts.Select(pair => new OwnedMount(
            pair.Key,
            _items.Value.GetValueOrDefault(pair.Value.RideId),
            pair.Value.Level,
            pair.Value.IsMale,
            pair.Value.IsSterile,
            pair.Value.IsSenile,
            ValueOf(pair.Value, MountGaugeKind.Love),
            ValueOf(pair.Value, MountGaugeKind.Maturity),
            ValueOf(pair.Value, MountGaugeKind.Stamina),
            pair.Value.Serenity,
            Stable.Place));
    }

    // The items among those shown that are mounts, by where they are.
    private static ILookup<int, OwnedMount> Packed(IEnumerable<ObjectItem?> items, int place)
    {
        return items.OfType<ObjectItem>().Where(IsMount).ToLookup(
            item => item.Sources.Count is 0 ? place : item.Sources[0].Source switch
            {
                InventorySource.Bank => Stable.Bank,
                InventorySource.HavenBag => Stable.HavenBag,
                _ => Stable.Bags,
            },
            item => new OwnedMount(
                NameOf(item.Uid),
                item.ItemId,
                0,
                ValueOf(item, Sex) is 1,
                Has(item, Sterile),
                !Has(item, Sterile) && !Has(item, Fertile),
                ValueOf(item, FirstGauge),
                ValueOf(item, FirstGauge + 1),
                ValueOf(item, FirstGauge + 2),
                ValueOf(item, Serenity),
                Stable.Bags));
    }

    private static bool IsMount(ObjectItem item)
    {
        return Has(item, Sex) && Has(item, Serenity);
    }

    private static bool Has(ObjectItem item, int effect)
    {
        return item.Effects.Any(line => line.EffectId == effect);
    }

    private static int ValueOf(ObjectItem item, int effect)
    {
        return item.Effects.FirstOrDefault(line => line.EffectId == effect)?.Value ?? 0;
    }

    private static string NameOf(int uid)
    {
        return $"item {uid}";
    }

    private static int ValueOf(GameMount mount, MountGaugeKind kind)
    {
        return mount.Gauges.FirstOrDefault(gauge => gauge.Kind == kind)?.Value ?? 0;
    }

    public void OnSessionStarted(GameSession session)
    {
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frame);

        if (!frame.IsRead)
            return;

        var window = _windows.GetOrCreateValue(session);

        switch (frame.Content)
        {
            case InventoryContentEvent content:
                Pack(session, Packed(content.Objects.Select(stack => stack.Item), Stable.Bags), Stable.Bags);
                break;
            case ExchangeStartedWithStorageEvent opened:
                window.Storage = opened.Type switch { ExchangeType.Storage => Stable.Bank, ExchangeType.HavenBag => Stable.HavenBag, _ => null };
                break;
            case ExchangeStartedWithTabbedStorageEvent:
                window.Storage = null;
                break;

            // The haven bag's chest is no bank, and the guild's holds none of the account's (D747).
            case StorageContentEvent content when window.Storage is { } place:
                Pack(session, Packed(content.Objects.Select(stack => stack.Item), place), place);
                break;
            case ObjectAddedEvent { Object.Item: { } added } when IsMount(added):
                Note(session, known => known.With(Stable.Bags, Packed([added], Stable.Bags)[Stable.Bags], isWhole: false));
                break;
            case ObjectDeletedEvent deleted when Holds(session, deleted.Uid):
                Note(session, known => known with { Mounts = known.Mounts.Remove(NameOf(deleted.Uid)) });
                break;
            case PaddockOpenRequest { ContentCase: PaddockOpenRequest.ContentOneofCase.PaddockIndex } request:
                window.Next = request.PaddockIndex;
                break;
            case PaddockOpenedBySkillEvent opened when window.Waiting is { } waiting:
                window.Waiting = null;
                window.Paddock = opened.PaddockId;
                See(session, window, waiting);
                break;
            case PaddockOpenedBySkillEvent opened:
                window.Next = opened.PaddockId;
                break;
            case PaddockOpenResponse { Success.Paddock: { } paddock }:
                window.Paddock = window.Next;
                window.Next = null;
                window.Waiting = window.Paddock is null ? paddock : null;
                See(session, window, paddock);
                break;
            case PaddockUpdateEvent { Paddock: { } paddock }:
                See(session, window, paddock);
                break;
            case StableInformationResponse { Information: { } information }:
                See(session, information);
                break;
            case StableRefreshEvent refresh:
                if (refresh.Information is { } stable)
                    See(session, stable);

                if (refresh.Paddock is { } own)
                    See(session, window, own);

                break;
            case MountBreedingResponse { Success: { } success }:
                Note(session, known =>
                {
                    var grown = known.With(Stable.Place, Read(success.Young), isWhole: false);

                    // The parents stay where they are.
                    return grown with { Mounts = grown.Mounts.SetItems(Read(success.Updated).Select(mount => KeyValuePair.Create(mount.Id, mount with { Paddock = grown.Mounts.GetValueOrDefault(mount.Id)?.Paddock ?? Stable.Place }))) };
                });
                break;
        }
    }

    private bool Holds(GameSession session, int uid)
    {
        return session.Account is { } account && _book.Of(account.Id)?.Mounts.ContainsKey(NameOf(uid)) is true;
    }

    // What is shown is all that is there.
    private void Pack(GameSession session, ILookup<int, OwnedMount> mounts, int place)
    {
        if (session.Account is not { } account || (mounts.Count is 0 && _book.Of(account.Id)?.Mounts.Values.Any(mount => mount.Paddock == place) is not true))
            return;

        Note(session, known => mounts.Select(group => group.Key).Append(place).Distinct().Aggregate(known, (stable, where) => stable.With(where, mounts[where], isWhole: true)));
    }

    private void See(GameSession session, StableInformation information)
    {
        Note(session, known => known.With(Stable.Place, Read(information.Mounts), isWhole: true) with
        {
            At = _time.GetUtcNow(),
            Paddocks = known.Paddocks.SetItems(information.Paddocks.Select(pair => KeyValuePair.Create(pair.Key, known.Paddocks.GetValueOrDefault(pair.Key) is { } read && read.Count == pair.Value ? read : new PaddockReading(null, pair.Value, [])))),
        });
    }

    private void See(GameSession session, Window window, Paddock paddock)
    {
        if (window.Paddock is not { } number)
            return;

        Note(session, known => known.With(number, Read(paddock.Mounts), isWhole: true) with
        {
            Paddocks = known.Paddocks.SetItem(number, new PaddockReading(_time.GetUtcNow(), paddock.Mounts.Count, [.. paddock.Active.Select(gauge => (PaddockGauge)((int)gauge + 1))])),
        });
    }

    private void Note(GameSession session, Func<Stable, Stable> change)
    {
        if (session.Account is { } account)
            _book.Note(account.Id, account.ServerId, change);
    }

    // The paddock a session has open.
    private sealed class Window
    {
        public int? Next { get; set; }

        public int? Paddock { get; set; }

        public int? Storage { get; set; }

        public Paddock? Waiting { get; set; }
    }
}
