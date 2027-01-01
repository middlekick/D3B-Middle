using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.Bot.Characters;

namespace D3B.App.ViewModels.Studio;

/// <summary>The stop planned: who stops, at an hour or once every character is done, its fight over first (D657, D796).</summary>
/// <remarks>
/// A stop at an hour outlives a restart of the app, and is forgotten once its hour went by while it was closed; a stop that waits
/// for the characters to be done is not, since a restart ends what they were doing. The computer is never chosen by itself, and
/// its shutdown leaves a minute to take it back.
/// </remarks>
internal sealed partial class ScheduledStopViewModel : ObservableObject
{
    /// <summary>How long a fight is waited for.</summary>
    internal static readonly TimeSpan LongestFight = TimeSpan.FromMinutes(20);

    /// <summary>How long nobody plays before all is said to be done: a new connection or a start between two profiles is no end.</summary>
    internal static readonly TimeSpan Quiet = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan _countdown = TimeSpan.FromMinutes(1);

    private readonly BotsViewModel _bots;
    private readonly Localizer _localizer;
    private readonly TimeProvider _time;
    private readonly Action _shutDown;
    private readonly Action _keepOn;
    private readonly AppPreferences? _preferences;
    private StopPlan? _plan;
    private DateTimeOffset? _playedAt;
    private DateTimeOffset? _off;
    private string? _said;

    /// <summary>Gets the character a stop of one, or of its team, is planned for.</summary>
    public Func<BotViewModel?> Chosen { get; init; } = () => null;

    /// <summary>Gets what closes the app.</summary>
    public Action? Close { get; init; }

    /// <summary>Gets where the shutdown to come is said.</summary>
    public Toasts? Toasts { get; init; }

    /// <summary>Gets who can be stopped.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StopChoiceViewModel> Choices { get; private set; } = [];

    /// <summary>Gets or sets who stops.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanWait), nameof(IsAtHour))]
    public partial StopScope Scope { get; set; } = StopScope.Everyone;

    /// <summary>Gets or sets whether the stop waits for every character to be done, rather than for an hour.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAtHour))]
    public partial bool WhenDone { get; set; }

    /// <summary>Gets or sets in how many hours.</summary>
    [ObservableProperty]
    public partial decimal? Hours { get; set; } = 5;

    /// <summary>Gets whether a stop is planned.</summary>
    [ObservableProperty]
    public partial bool IsPlanned { get; private set; }

    /// <summary>Gets whether the computer is about to shut down.</summary>
    [ObservableProperty]
    public partial bool IsCountingDown { get; private set; }

    /// <summary>Gets what is planned, in words.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    /// <summary>Gets whether the stop can wait for every character to be done: one that only stops them has nothing to do then.</summary>
    public bool CanWait => Scope is StopScope.App or StopScope.Computer;

    /// <summary>Gets whether the stop is at an hour.</summary>
    public bool IsAtHour => !CanWait || !WhenDone;

    /// <summary>Initializes a new instance of the <see cref="ScheduledStopViewModel"/> class.</summary>
    /// <param name="bots">The characters.</param>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="time">The clock.</param>
    /// <param name="shutDown">Shuts the computer down in a minute.</param>
    /// <param name="keepOn">Takes that back.</param>
    /// <param name="preferences">Where the stop planned is kept.</param>
    public ScheduledStopViewModel(BotsViewModel bots, Localizer localizer, TimeProvider? time = null, Action? shutDown = null, Action? keepOn = null, AppPreferences? preferences = null)
    {
        _bots = bots;
        _localizer = localizer;
        _time = time ?? TimeProvider.System;
        _shutDown = shutDown ?? (() => Ask("/s /t 60"));
        _keepOn = keepOn ?? (() => Ask("/a"));
        _preferences = preferences;

        if (preferences?.Stop is not { At: { } at } kept)
            return;

        if (at > _time.GetUtcNow())
        {
            _plan = kept;
            Scope = kept.Scope;
            IsPlanned = true;
        }
        else
        {
            preferences.RememberStop(null);
        }
    }

    private static void Ask(string what)
    {
        using var process = Process.Start(new ProcessStartInfo("shutdown.exe", what) { UseShellExecute = false, CreateNoWindow = true });
    }

    /// <summary>Stops who is to be, once it is time.</summary>
    public void Refresh()
    {
        Offer();

        var now = _time.GetUtcNow();

        if (_off is { } off)
        {
            if (now >= off)
                KeepOn();

            return;
        }

        if (_plan is not { } plan)
            return;

        var running = Concerned(plan).Where(bot => bot.IsConnected && bot.IsActivityRunning).ToList();

        if (plan.At is not { } at)
        {
            if (running.Count > 0)
                _playedAt = now;

            Text = _localizer.Format("StopWhenDone", NameOf(plan));

            if (_playedAt is { } last && now - last >= Quiet)
                End(plan);

            return;
        }

        if (now < at)
        {
            Text = _localizer.Format("StopPlannedFor", at.ToLocalTime().ToString("t", _localizer.Culture), NameOf(plan));

            return;
        }

        // A pause in a fight would leave it unplayed: a character in one is stopped once it is over.
        var fighting = now - at < LongestFight ? running.Where(bot => bot.Bot.State.IsFighting).ToList() : [];

        foreach (var bot in running.Except(fighting))
            bot.Bot.Activity?.Stop(scheduled: true);

        if (fighting.Count > 0)
            Text = _localizer["StopFinishingFights"];
        else
            End(plan);
    }

    private IEnumerable<BotViewModel> Concerned(StopPlan plan)
    {
        if (plan.Scope is not (StopScope.Character or StopScope.Team))
            return _bots.Items;

        var key = new CharacterKey(plan.AccountId, plan.CharacterId);
        var party = plan.Scope is StopScope.Team ? _bots.Items.FirstOrDefault(bot => bot.Bot.Key == key)?.Bot.State.Party : null;

        return _bots.Items.Where(bot => bot.Bot.Key == key || party?.Members.Contains(bot.Bot.Key.CharacterId) is true);
    }

    private string NameOf(StopPlan plan)
    {
        var character = _bots.Items.FirstOrDefault(bot => bot.Bot.Key == new CharacterKey(plan.AccountId, plan.CharacterId))?.Name ?? _localizer["StopThisCharacter"];

        return plan.Scope is StopScope.Character ? character : plan.Scope is StopScope.Team ? _localizer.Format("StopTeamOf", character) : _localizer["StopScope" + plan.Scope];
    }

    private void Offer()
    {
        var character = Chosen()?.Name ?? "";
        var said = string.Join('|', _localizer.Culture.Name, character, Scope);

        if (said == _said)
            return;

        _said = said;
        Choices = [.. Enum.GetValues<StopScope>().Select(scope => new StopChoiceViewModel(
            scope,
            scope is StopScope.Character && character.Length > 0 ? character : scope is StopScope.Team && character.Length > 0 ? _localizer.Format("StopTeamOf", character) : _localizer["StopScope" + scope],
            _localizer["StopDetail" + scope],
            scope == Scope,
            new RelayCommand(() => Scope = scope)))];
    }

    partial void OnScopeChanged(StopScope value)
    {
        Offer();
    }

    private void End(StopPlan plan)
    {
        Cancel();

        if (plan.Scope is StopScope.App)
        {
            Close?.Invoke();
        }
        else if (plan.Scope is StopScope.Computer)
        {
            _off = _time.GetUtcNow() + _countdown;
            IsCountingDown = true;
            Text = _localizer["StopCountdown"];
            Toasts?.Alert(new Toast(Text, Tone.Warning, _localizer["StopKeepOn"], KeepComputerOn));
            _shutDown();
        }
    }

    [RelayCommand]
    private void Plan()
    {
        if (IsPlanned || IsCountingDown || (IsAtHour && Hours is not > 0))
            return;

        var key = Chosen()?.Bot.Key;

        if (Scope is StopScope.Character or StopScope.Team && key is null)
            return;

        _plan = new StopPlan(Scope, IsAtHour ? _time.GetUtcNow() + TimeSpan.FromHours((double)Hours!.Value) : null, key?.AccountId ?? 0, key?.CharacterId ?? 0);
        _playedAt = null;
        _preferences?.RememberStop(_plan.At is null ? null : _plan);
        IsPlanned = true;
        Refresh();
    }

    [RelayCommand]
    private void Cancel()
    {
        _plan = null;
        _preferences?.RememberStop(null);
        IsPlanned = false;
        Text = "";
    }

    [RelayCommand]
    private void KeepComputerOn()
    {
        if (_off is null)
            return;

        _keepOn();
        KeepOn();
    }

    private void KeepOn()
    {
        _off = null;
        IsCountingDown = false;
        Text = "";
    }
}
