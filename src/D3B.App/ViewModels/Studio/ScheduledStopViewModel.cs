using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;

namespace D3B.App.ViewModels.Studio;

/// <summary>Stops every character after a while, its fight finished, then shuts the computer down if asked (D657).</summary>
internal sealed partial class ScheduledStopViewModel : ObservableObject
{
    /// <summary>How long a fight under way is waited for, before it is left.</summary>
    internal static readonly TimeSpan LongestFight = TimeSpan.FromMinutes(20);

    private readonly BotsViewModel _bots;
    private readonly Localizer _localizer;
    private readonly TimeProvider _time;
    private readonly Action _shutDown;
    private DateTimeOffset? _at;

    /// <summary>Gets or sets in how many hours.</summary>
    [ObservableProperty]
    public partial decimal? Hours { get; set; } = 5;

    /// <summary>Gets or sets whether the computer is shut down next.</summary>
    [ObservableProperty]
    public partial bool ShutsDown { get; set; }

    /// <summary>Gets whether a stop is planned.</summary>
    [ObservableProperty]
    public partial bool IsPlanned { get; private set; }

    /// <summary>Gets when it is, or that the fights are being finished.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    /// <summary>Initializes a new instance of the <see cref="ScheduledStopViewModel"/> class.</summary>
    /// <param name="bots">The bots.</param>
    /// <param name="localizer">The localizer.</param>
    /// <param name="time">The clock; the computer's by default.</param>
    /// <param name="shutDown">Shuts the computer down; Windows' own command by default, which leaves a minute to cancel it.</param>
    public ScheduledStopViewModel(BotsViewModel bots, Localizer localizer, TimeProvider? time = null, Action? shutDown = null)
    {
        _bots = bots;
        _localizer = localizer;
        _time = time ?? TimeProvider.System;
        _shutDown = shutDown ?? ShutDown;
    }

    private static void ShutDown()
    {
        using var process = Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t 60") { UseShellExecute = false, CreateNoWindow = true });
    }

    /// <summary>Looks at the clock: called as the app refreshes.</summary>
    public void Refresh()
    {
        if (_at is not { } at)
            return;

        var now = _time.GetUtcNow();

        if (now < at)
        {
            Text = _localizer.Format(ShutsDown ? "StopPlannedShutDown" : "StopPlannedAt", at.ToLocalTime().ToString("t", _localizer.Culture));

            return;
        }

        // A pause in a fight would leave it unplayed: a character in one is stopped once it is over.
        var running = _bots.Items.Where(bot => bot.IsConnected && bot.IsActivityRunning).ToList();
        var fighting = now - at < LongestFight ? running.Where(bot => bot.Bot.State.IsFighting).ToList() : [];

        foreach (var bot in running.Except(fighting))
            bot.Bot.Activity?.Stop(scheduled: true);

        if (fighting.Count > 0)
        {
            Text = _localizer["StopFinishingFights"];

            return;
        }

        var shutsDown = ShutsDown;

        Cancel();

        if (shutsDown)
            _shutDown();
    }

    [RelayCommand]
    private void Plan()
    {
        if (Hours is not { } hours || hours <= 0)
            return;

        _at = _time.GetUtcNow() + TimeSpan.FromHours((double)hours);
        IsPlanned = true;
        Refresh();
    }

    [RelayCommand]
    private void Cancel()
    {
        _at = null;
        IsPlanned = false;
        Text = "";
    }
}
