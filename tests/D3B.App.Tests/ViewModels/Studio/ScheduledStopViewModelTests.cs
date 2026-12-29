using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Tests.Activities;
using D3B.Bot.Tests.Runtime;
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
        var stop = new ScheduledStopViewModel(bots, _localizer, _play.Time, () => _shutDowns++) { Hours = 2, ShutsDown = true };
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
        var stop = new ScheduledStopViewModel(new BotsViewModel(_localizer), _localizer, _play.Time, () => _shutDowns++) { Hours = 1, ShutsDown = true };

        stop.PlanCommand.Execute(null);
        stop.CancelCommand.Execute(null);
        _play.Time.Advance(TimeSpan.FromHours(2));
        stop.Refresh();

        Assert.Equal((false, 0, ""), (stop.IsPlanned, _shutDowns, stop.Text));
    }
}
