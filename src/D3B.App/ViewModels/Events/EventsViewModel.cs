using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Localization;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Storage.Events;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Events;

/// <summary>The notifications: what happened to the characters over 90 days, what is still to settle, and what shows a toast (D759, D760).</summary>
internal sealed partial class EventsViewModel : ObservableObject
{
    private const int MostRows = 200;
    private const int MostToLookAt = 3;

    private readonly Toasts _toasts;
    private readonly AppPreferences? _preferences;
    private readonly HashSet<int> _new = [];
    private readonly Dictionary<object, KeptEvent> _asked = [];
    private EventBook? _book;
    private UnusualBook? _unusual;
    private AccountBook? _accounts;
    private GameTextFormatter? _says;
    private TimeProvider _time = TimeProvider.System;
    private int? _unfolded;
    private (int Version, CultureInfo Culture, int? Unfolded, EventsFilter Filter, string Replays)? _read;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets whether each kind of event shows a toast.</summary>
    public IReadOnlyList<AlertViewModel> Alerts { get; }

    /// <summary>Gets or sets whether Windows says the alerts too while the app is not in front (D798).</summary>
    [ObservableProperty]
    public partial bool SaysInWindows { get; set; }

    /// <summary>Gets or sets whether the characters' names show in them.</summary>
    [ObservableProperty]
    public partial bool ShowsNames { get; set; }

    /// <summary>Gets the events listed, the latest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<EventRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets the last problems still to settle: the home page's.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToLookAt))]
    public partial IReadOnlyList<EventRowViewModel> ToLookAt { get; private set; } = [];

    /// <summary>Gets how many problems are still to settle.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMore))]
    [NotifyCanExecuteChangedFor(nameof(SettleAllCommand))]
    public partial int OpenCount { get; private set; }

    /// <summary>Gets how many events the player did not see.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    public partial int Unread { get; private set; }

    /// <summary>Gets what the bell says.</summary>
    [ObservableProperty]
    public partial string BellTip { get; private set; } = "";

    /// <summary>Gets which events are listed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsAll), nameof(ShowsOpen), nameof(ShowsNews))]
    public partial EventsFilter Filter { get; private set; }

    /// <summary>Gets or sets what opens this page.</summary>
    public Action? PageRequested { get; set; }

    /// <summary>Gets or sets what shows a character's journal.</summary>
    public Action<CharacterKey>? JournalRequested { get; set; }

    /// <summary>Gets or sets what finds how to open a profile by its name.</summary>
    public Func<string, Action?>? ProfileOpener { get; set; }

    /// <summary>Gets or sets what finds how to start a character's activity again, by its name; none while it cannot.</summary>
    public Func<CharacterKey, string, Action?>? Replayer { get; set; }

    /// <summary>Gets or sets what shows the prices to confirm.</summary>
    public Action? PricesRequested { get; set; }

    /// <summary>Gets whether something waits to be settled.</summary>
    public bool HasToLookAt => ToLookAt.Count > 0;

    /// <summary>Gets whether more waits than the home page lists.</summary>
    public bool HasMore => OpenCount > MostToLookAt;

    /// <summary>Gets whether something came the player did not see.</summary>
    public bool HasUnread => Unread > 0;

    /// <summary>Gets whether nothing is listed.</summary>
    public bool IsEmpty => Rows.Count is 0;

    /// <summary>Gets whether every event is listed.</summary>
    public bool ShowsAll => Filter is EventsFilter.All;

    /// <summary>Gets whether the problems to settle are listed.</summary>
    public bool ShowsOpen => Filter is EventsFilter.Open;

    /// <summary>Gets whether what went well is listed.</summary>
    public bool ShowsNews => Filter is EventsFilter.News;

    /// <summary>Initializes a new instance of the <see cref="EventsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the window says in its toasts.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public EventsViewModel(Localizer localizer, Toasts toasts, AppPreferences? preferences)
    {
        Localizer = localizer;
        _toasts = toasts;
        _preferences = preferences;

        // An activity that began anew goes on by itself: kept, but said only if the owner asks.
        toasts.Muted.UnionWith((preferences?.MutedAlerts ?? [nameof(EventKind.Restarted)]).Select(name => Enum.TryParse<EventKind>(name, out var kind) ? kind : (EventKind?)null).OfType<EventKind>());
        (ShowsNames, SaysInWindows) = (preferences?.Notices.ShowsNames is true, preferences?.Notices.IsOn is true);
        Alerts = [.. Enum.GetValues<EventKind>().Select(kind => new AlertViewModel(kind, !toasts.Muted.Contains(kind), KeepAlerts))];
    }

    /// <summary>Reads what happened again.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    /// <param name="isShown">Whether the page shows: what it lists is then read.</param>
    public void Refresh(IServiceProvider? services, bool isShown)
    {
        if (services is not null && _book is null)
        {
            _book = services.GetService<EventBook>();
            _unusual = services.GetService<UnusualBook>();
            _accounts = services.GetService<AccountBook>();
            _says = new GameTextFormatter(Localizer, services.GetService<GameWorld>(), services.GetService<GameTexts>(), services.GetService<GameTables>());
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        }

        if (_book is not { } book)
            return;

        FollowPrices(book);

        if (isShown && book.Events.Any(one => !one.IsRead))
        {
            _new.UnionWith(book.Events.Where(one => !one.IsRead).Select(one => one.Id));
            book.MarkRead();
        }

        // A character back in game, or one that began to play, changes what can be started again.
        var replays = string.Join(',', book.Events.Where(CanReplay).Where(one => Replayer?.Invoke(one.Character, one.Activity) is not null).Select(one => one.Id));
        var asked = (book.Version, Localizer.Culture, _unfolded, Filter, replays);

        if (asked == _read)
            return;

        _read = asked;
        Unread = book.Events.Count(one => !one.IsRead);
        OpenCount = book.Events.Count(one => one.IsOpen);
        BellTip = Unread > 0 ? Localizer.Plural("EventsUnread", Unread) : Localizer["Events"];
        ToLookAt = [.. book.Events.Where(one => one.IsOpen).Take(MostToLookAt).Select(RowOf)];
        Rows = [.. book.Events.Where(one => Filter is EventsFilter.All || (Filter is EventsFilter.Open ? one.IsOpen : one.Kind is EventKind.Done or EventKind.LevelUp)).Take(MostRows).Select(RowOf)];

        foreach (var alert in Alerts)
            alert.Name = Localizer["Event" + alert.Kind];
    }

    /// <summary>Has nothing shown as new any more: the page is opened again.</summary>
    public void Open()
    {
        _new.Clear();
        _read = null;
    }

    private static Tone ToneOf(KeptEvent one)
    {
        return one.Kind switch
        {
            EventKind.Failed => Tone.Danger,
            EventKind.Done or EventKind.LevelUp => Tone.Success,
            EventKind.Restarted => Tone.Info,
            _ => Tone.Warning,
        };
    }

    // The prices to agree to live in the host's memory alone (D757): each is noted once, and settled once answered.
    private void FollowPrices(EventBook book)
    {
        var pending = _unusual?.Pending ?? [];

        foreach (var operation in pending.Where(operation => !_asked.ContainsKey(operation.Key)))
        {
            var name = _accounts?.Find(operation.Character)?.Name ?? "";
            var noted = new KeptEvent
            {
                Kind = EventKind.ToConfirm,
                AccountId = operation.Character.AccountId,
                CharacterId = operation.Character.CharacterId,
                Name = name,
                Reason = new RunReason(new Dictionary<string, string> { ["en"] = "{0} × {1}" }, [GameTextValue.Number(operation.Quantity), GameTextValue.Item(operation.ItemId)]),
            };

            _asked.Add(operation.Key, noted);

            if (book.Note(noted))
                _toasts.Show(EventKind.ToConfirm, new Toast(Localizer.Format("ToastToConfirm", name), Tone.Warning, Localizer["Prices"], () => PricesRequested?.Invoke()));
        }

        foreach (var (key, noted) in _asked.Where(asked => !pending.Any(operation => operation.Key.Equals(asked.Key))).ToList())
        {
            _asked.Remove(key);
            book.Solve(noted.IsLike);
        }
    }

    private EventRowViewModel RowOf(KeptEvent one)
    {
        var culture = Localizer.Culture;
        var often = _book!.Events.Where(one.IsLike).Sum(other => other.Count);
        var profile = one.Kind is EventKind.ToConfirm ? PricesRequested : one.Activity.Length > 0 ? ProfileOpener?.Invoke(one.Activity) : null;

        var replay = CanReplay(one) ? Replayer?.Invoke(one.Character, one.Activity) : null;

        return new EventRowViewModel
        {
            Id = one.Id,
            Title = one.Level is { } level ? Localizer.Format("EventLevel", level) : Localizer["Event" + one.Kind],
            Who = string.Join(" · ", new[] { one.Name, one.Activity }.Where(said => said.Length > 0)),
            When = Local(one.LastAt),
            Reason = one.Reason is { } reason ? _says?.Say(reason.In(culture)) ?? "" : "",
            Facts = [.. FactsOf(one)],
            Often = string.Join(" · ", new[]
            {
                often > 1 ? Localizer.Format("EventOften", often, EventBook.MostDays) : "",
                one.IsProblem && one.SolvedAt is { } solved ? Localizer.Format("EventSettledAt", Local(solved)) : "",
            }.Where(said => said.Length > 0)),
            Tone = ToneOf(one),
            IsOpen = one.IsOpen,
            IsNew = _new.Contains(one.Id),
            IsUnfolded = _unfolded == one.Id,
            Understand = new RelayCommand(() => Understand(one.Id)),
            Settle = new RelayCommand(() => Settle(one.Id)),
            Journal = new RelayCommand(() => JournalRequested?.Invoke(one.Character)),
            Open = profile is null ? null : new RelayCommand(profile),
            Replay = replay is null ? null : new RelayCommand(replay),
            ReplayText = Localizer[one.Kind is EventKind.Cut ? "EventResume" : "EventReplay"],
            OpenText = Localizer[one.Kind is EventKind.ToConfirm ? "EventOpenPrices" : "EventOpenProfile"],
        };
    }

    // The summary is above: why, and how often. Then what was wanted, tried, to do, and what it costs.
    private IEnumerable<EventFact> FactsOf(KeptEvent one)
    {
        var isTold = one.IsProblem || one.Kind is EventKind.Restarted;

        if (isTold && one.Activity.Length > 0)
        {
            var doing = one.Doing is { } said ? _says?.Say(said.In(Localizer.Culture)) ?? "" : "";

            yield return new EventFact(Localizer["SheetWanted"], doing.Length > 0 ? $"{one.Activity} · {doing}" : one.Activity);
        }

        if (one.Kind is EventKind.Failed or EventKind.Full or EventKind.GivenUp)
            yield return new EventFact(Localizer["SheetTries"], one.Tries > 0 ? Localizer.Plural("SheetTried", one.Tries) : Localizer["SheetTriedNone"]);

        yield return new EventFact(Localizer["SheetToDo"], Localizer[EventAdvice.KeyOf(one)]);

        if (!isTold)
            yield break;

        yield return new EventFact(Localizer["SheetResume"], Localizer[one is { Kind: EventKind.Failed, IsFinal: true } ? "SheetResumeFinal" : "SheetResume" + one.Kind]);
        yield return new EventFact(Localizer["SheetCost"], Localizer["SheetCost" + one.Kind]);
    }

    private static bool CanReplay(KeptEvent one)
    {
        return one is { IsOpen: true, Activity.Length: > 0, Kind: EventKind.Failed or EventKind.Full or EventKind.Cut };
    }

    private string Local(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone);

        return local.ToString(local.Date == _time.GetLocalNow().Date ? "t" : "g", Localizer.Culture);
    }

    /// <summary>Shows the last problem of a character unfolded, or the page alone when it has none.</summary>
    /// <param name="character">The character.</param>
    public void Explain(CharacterKey character)
    {
        Explain(_book?.Events.FirstOrDefault(one => one.IsProblem && one.Character == character)?.Id);
    }

    private void Explain(int? id)
    {
        _unfolded = id;
        Filter = EventsFilter.All;
        PageRequested?.Invoke();
    }

    // From the home page, the page opens on it; there, it folds and unfolds.
    private void Understand(int id)
    {
        if (_unfolded == id)
            _unfolded = null;
        else
            Explain(id);
    }

    private void Settle(int id)
    {
        _book?.Solve(one => one.Id == id);
    }

    /// <summary>Gives what Windows says of a toast, if the owner asked for it (D798).</summary>
    /// <param name="text">What the toast says.</param>
    /// <param name="names">The characters' names, hidden unless the owner asked for them too: they would show on a locked screen.</param>
    /// <returns>The words, or <see langword="null"/> for none.</returns>
    public string? NoticeOf(string text, IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(names);

        if (!SaysInWindows)
            return null;

        return ShowsNames ? text : names.Where(name => name.Length > 0).OrderByDescending(name => name.Length).Aggregate(text, (said, name) => said.Replace(name, Localizer["NoticeSomeone"], StringComparison.Ordinal));
    }

    partial void OnSaysInWindowsChanged(bool value)
    {
        _preferences?.RememberNotices(new NoticeChoice(SaysInWindows, ShowsNames));
    }

    partial void OnShowsNamesChanged(bool value)
    {
        _preferences?.RememberNotices(new NoticeChoice(SaysInWindows, ShowsNames));
    }

    private void KeepAlerts()
    {
        // Called as each is made too.
        if (Alerts is null)
            return;

        _toasts.Muted.Clear();
        _toasts.Muted.UnionWith(Alerts.Where(alert => !alert.IsOn).Select(alert => alert.Kind));
        _preferences?.RememberMutedAlerts(_toasts.Muted.Select(kind => kind.ToString()));
    }

    [RelayCommand]
    private void Show(EventsFilter filter)
    {
        Filter = filter;
    }

    [RelayCommand]
    private void ShowPage()
    {
        PageRequested?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanSettleAll))]
    private void SettleAll()
    {
        // A price to confirm is answered on its own page.
        _book?.Solve(one => one.Kind is not EventKind.ToConfirm);
    }

    private bool CanSettleAll()
    {
        return OpenCount > 0;
    }
}
