using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Targets;
using D3B.Bot.Banks;
using D3B.Bot.Breeding;
using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Quests;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Home;

/// <summary>What the connected characters have to do today, a line for each kind and no more (D828). It opens pages; it starts nothing.</summary>
internal sealed partial class DailyViewModel : ObservableObject
{
    // A lot lives four weeks: three days are enough to take it back before it ends.
    private static readonly TimeSpan _endsSoon = TimeSpan.FromDays(3);

    private readonly Localizer _localizer;
    private readonly BotsViewModel _bots;
    private readonly AppPreferences? _preferences;
    private readonly HashSet<DailyKind> _ticked = [];
    private readonly Action<DailyKind> _open;
    private DateOnly _day;

    /// <summary>Gets the lines.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial IReadOnlyList<DailyLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets whether something is left to do today.</summary>
    public bool IsShown => Lines.Count > 0;

    /// <summary>Initializes a new instance of the <see cref="DailyViewModel"/> class.</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="preferences">What keeps the lines ticked, or <see langword="null"/>.</param>
    /// <param name="open">Opens the page a line is about.</param>
    public DailyViewModel(Localizer localizer, BotsViewModel bots, AppPreferences? preferences, Action<DailyKind> open)
    {
        _localizer = localizer;
        _bots = bots;
        _preferences = preferences;
        _open = open;
    }

    /// <summary>Looks again.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        var states = _bots.Items.Where(bot => bot.IsConnected).Select(bot => bot.Bot.State).ToList();
        var time = services?.GetService<TimeProvider>() ?? TimeProvider.System;
        var day = DateOnly.FromDateTime(time.GetLocalNow().Date);

        if (day != _day)
        {
            _day = day;
            _ticked.Clear();
            _ticked.UnionWith(Enum.GetValues<DailyKind>().Where(kind => _preferences?.Ticked.GetValueOrDefault($"{kind}") == day));
        }

        var texts = services is null || states.Count is 0 ? [] : Enum.GetValues<DailyKind>().Where(kind => !_ticked.Contains(kind))
            .Select(kind => (Kind: kind, Text: TextOf(kind, services, states, time.GetUtcNow()))).Where(line => line.Text.Length > 0).ToList();

        if (!texts.SequenceEqual(Lines.Select(line => (line.Kind, line.Text))))
            Lines = [.. texts.Select(line => new DailyLineViewModel(line.Kind, line.Text, new RelayCommand(() => _open(line.Kind)), new RelayCommand(() => Tick(line.Kind))))];
    }

    private void Tick(DailyKind kind)
    {
        _ticked.Add(kind);
        _preferences?.RememberTicked($"{kind}", _day);
        Lines = [.. Lines.Where(line => line.Kind != kind)];
    }

    private string TextOf(DailyKind kind, IServiceProvider services, List<CharacterState> states, DateTimeOffset now)
    {
        return kind switch
        {
            DailyKind.Almanax => AlmanaxOf(services, states),
            DailyKind.Notices => NoticesOf(services, states),
            DailyKind.Sales => SalesOf(services, states, now),
            DailyKind.Mounts => MountsOf(services, states),
            _ => TargetsOf(services, states),
        };
    }

    // The game says which quests were ever finished, never which one is the day's: only the player knows it is done.
    private string AlmanaxOf(IServiceProvider services, List<CharacterState> states)
    {
        return services.GetService<GameTables>()?.Quests is { } quests
            ? _localizer[states.Any(state => state.Quests.Keys.Any(id => quests.TryGetQuest(id, out var quest) && quest.CategoryId is QuestCategory.Almanax)) ? "DailyAlmanaxTaken" : "DailyAlmanax"]
            : "";
    }

    private string NoticesOf(IServiceProvider services, List<CharacterState> states)
    {
        if (services.GetService<GameTables>()?.Quests is not { } quests || services.GetService<QuestBook>() is not { } book)
            return "";

        var taken = states.Sum(state => state.Quests.Keys.Count(id => quests.TryGetQuest(id, out var quest) && quest.CategoryId is QuestCategory.Wanted));

        if (taken > 0)
            return _localizer.Plural("DailyNoticesTaken", taken);

        // Two characters may do the same one: the most one of them has is what is said.
        var open = states.Max(state => book.Notices.Keys.Count(id => quests.TryGetQuest(id, out var quest) && quest.Level <= state.Level && !state.FinishedQuests.Contains(id)));

        return open > 0 ? _localizer.Plural("DailyNotices", open) : "";
    }

    private string SalesOf(IServiceProvider services, List<CharacterState> states, DateTimeOffset now)
    {
        var days = (_preferences?.Market ?? new()).Days;
        var lots = (services.GetService<StockBook>()?.Lots.Values ?? []).Where(lot => states.Exists(state => state.Key.AccountId == lot.AccountId && state.ServerId == lot.ServerId)).ToList();
        var ending = lots.Count(lot => lot.EndsAt - now <= _endsSoon);
        var waiting = lots.Count(lot => lot.EndsAt - now > _endsSoon && now - lot.PutAt >= TimeSpan.FromDays(days));

        return ending + waiting > 0 ? _localizer.Format("DailySales", ending, waiting, days) : "";
    }

    private string MountsOf(IServiceProvider services, List<CharacterState> states)
    {
        var book = services.GetService<BreedingBook>();
        var ready = states.Select(state => state.Key.AccountId).Distinct().Sum(account => book?.Of(account)?.Mounts.Values.Count(mount => mount.IsReady) ?? 0);

        return ready > 0 ? _localizer.Plural("DailyMounts", ready) : "";
    }

    private string TargetsOf(IServiceProvider services, List<CharacterState> states)
    {
        var ledger = services.GetService<BankLedger>();
        var left = (_preferences?.Targets ?? []).Where(choice => states.Find(state => state.Key.ToId() == choice.Character) is { } state
            && TargetProgress.Of(choice.Target, state, ledger is not null && ledger.TryGet(state.Key.AccountId, state.ServerId, out var bank) ? bank : null) < choice.Target.Amount).ToList();

        return left.Count is 0 ? "" : left.Count is 1 ? _localizer.Format("DailyTarget", left[0].Name) : _localizer.Format("DailyTargets", left.Count, left[0].Name);
    }
}
