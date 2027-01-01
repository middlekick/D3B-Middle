using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Tests.Activities;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.App.Tests.ViewModels.Studio;

public sealed class ScheduledStopViewModelTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();
    private readonly Localizer _localizer = new(Localizer.English);
    private int _shutDowns;

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    [Fact]
    public async Task AtItsHourEveryCharacterStopsOnceItsFightIsOverThenTheComputerIsShutDown()
    {
        using var host = TestHosts.Of(_play);
        var bots = new BotsViewModel(_localizer);
        var stop = new ScheduledStopViewModel(bots, _localizer, _play.Time, () => _shutDowns++) { Hours = 2, Scope = StopScope.Computer };
        var (connection, bot) = await _play.EnterAsync(300);
        var activity = new TestActivity();
        var run = bot.StartActivity(activity);

        await activity.SteppingAsync(bot);
        stop.PlanCommand.Execute(null);
        _play.Time.Advance(TimeSpan.FromMinutes(119));
        bots.Refresh(host.Services);
        stop.Refresh();

        Assert.True(stop.IsPlanned);
        Assert.False(run.IsOver);

        // Due in the middle of a fight: it is played to its end.
        connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
        await bot.ProcessedAsync();
        _play.Time.Advance(TimeSpan.FromMinutes(2));
        bots.Refresh(host.Services);
        stop.Refresh();

        Assert.Equal((true, 0), (stop.IsPlanned, _shutDowns));
        Assert.False(run.IsOver);

        // Never over: left after a while.
        _play.Time.Advance(ScheduledStopViewModel.LongestFight);
        bots.Refresh(host.Services);
        stop.Refresh();
        await run.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal((false, 1), (stop.IsPlanned, _shutDowns));

        // Once: the next refreshes do nothing.
        stop.Refresh();
        Assert.Equal(1, _shutDowns);
    }

    [Fact]
    public void AStopCancelledStopsNothing()
    {
        var stop = new ScheduledStopViewModel(new BotsViewModel(_localizer), _localizer, _play.Time, () => _shutDowns++) { Hours = 1, Scope = StopScope.Computer };

        stop.PlanCommand.Execute(null);
        stop.CancelCommand.Execute(null);
        _play.Time.Advance(TimeSpan.FromHours(2));
        stop.Refresh();

        Assert.Equal((false, 0, ""), (stop.IsPlanned, _shutDowns, stop.Text));
    }

    private ScheduledStopViewModel Stop(BotsViewModel bots, AppPreferences? preferences = null, BotViewModel? chosen = null, Action? close = null)
    {
        return new ScheduledStopViewModel(bots, _localizer, _play.Time, () => _shutDowns++, () => _shutDowns--, preferences) { Chosen = () => chosen, Close = close };
    }

    [Fact]
    public void TheComputerIsNeverChosenByItselfAndItsShutdownCanBeTakenBack()
    {
        var stop = Stop(new BotsViewModel(_localizer));

        Assert.Equal((StopScope.Everyone, false), (stop.Scope, stop.WhenDone));

        stop.Scope = StopScope.Computer;
        stop.Hours = 1;
        stop.PlanCommand.Execute(null);
        _play.Time.Advance(TimeSpan.FromHours(1));
        stop.Refresh();

        Assert.Equal((true, 1), (stop.IsCountingDown, _shutDowns));

        stop.KeepComputerOnCommand.Execute(null);

        Assert.Equal((false, 0, ""), (stop.IsCountingDown, _shutDowns, stop.Text));

        // Once only: the countdown over, nothing is left to take back.
        stop.KeepComputerOnCommand.Execute(null);
        Assert.Equal(0, _shutDowns);
    }

    [Fact]
    public void AStopAtAnHourOutlivesARestartAndIsForgottenOnceItsHourWentBy()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.Combine("preferences.json");
        var first = Stop(new BotsViewModel(_localizer), AppPreferences.Load(path));

        first.Scope = StopScope.App;
        first.Hours = 3;
        first.PlanCommand.Execute(null);
        _play.Time.Advance(TimeSpan.FromHours(1));

        var again = Stop(new BotsViewModel(_localizer), AppPreferences.Load(path));

        Assert.Equal((true, StopScope.App), (again.IsPlanned, again.Scope));

        _play.Time.Advance(TimeSpan.FromHours(3));

        Assert.False(Stop(new BotsViewModel(_localizer), AppPreferences.Load(path)).IsPlanned);
        Assert.Null(AppPreferences.Load(path).Stop);
    }

    [Fact]
    public async Task OneCharacterStopsAloneAndTheAppClosesOnceNobodyPlays()
    {
        using var host = TestHosts.Of(_play);
        var bots = new BotsViewModel(_localizer);
        var closed = 0;
        var (_, one) = await _play.EnterAsync(300);
        var (_, other) = await _play.EnterAsync(301, TestPlay.MapId, TestPlay.Account with { Id = TestPlay.AccountId + 1 }, TestPlay.CharacterId + 1, "Other");
        var (first, second) = (new TestActivity(), new TestActivity());
        var run = one.StartActivity(first);
        var going = other.StartActivity(second);

        await first.SteppingAsync(one);
        await second.SteppingAsync(other);
        bots.Refresh(host.Services);

        var stop = Stop(bots, chosen: bots.Items.Single(bot => bot.Bot == one), close: () => closed++);

        stop.Scope = StopScope.Character;
        stop.Hours = 0.25m;
        stop.PlanCommand.Execute(null);
        _play.Time.Advance(TimeSpan.FromMinutes(15));
        bots.Refresh(host.Services);
        stop.Refresh();
        await run.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal((false, false), (going.IsOver, stop.IsPlanned));

        // Nobody plays for a while: a minute between two profiles is no end.
        stop.Scope = StopScope.App;
        stop.WhenDone = true;
        bots.Refresh(host.Services);
        stop.PlanCommand.Execute(null);
        going.Stop();
        await going.Completion.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _play.Time.Advance(TimeSpan.FromMinutes(1));
        bots.Refresh(host.Services);
        stop.Refresh();
        Assert.Equal((true, 0), (stop.IsPlanned, closed));

        _play.Time.Advance(ScheduledStopViewModel.Quiet);
        stop.Refresh();
        Assert.Equal((false, 1), (stop.IsPlanned, closed));
    }
}
