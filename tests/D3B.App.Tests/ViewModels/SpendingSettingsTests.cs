using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.AppSettings;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Data.Tests;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels;

public sealed class SpendingSettingsTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly FakeTimeProvider _time = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void TheLimitsHoldAtOnceAndTheStatusBarSaysWhatIsLeft()
    {
        var path = _directory.Combine("app.json");
        var live = new SpendingGate(_time);
        var shown = 0;
        var page = new SpendingViewModel(new Localizer(Localizer.English), AppPreferences.Load(path), new SpendingGate(_time)) { ShowLimits = () => shown++ };

        page.Refresh(live);
        Assert.Equal("No purchase allowed", page.Text);

        // Nothing to cut yet: the click leads to the limits.
        page.ToggleCommand.Execute(null);
        Assert.Equal((1, false), (shown, page.IsCut));

        page.SuggestCommand.Execute(null);
        Assert.Equal((200_000, 100_000), (live.PerDay, live.PerSession));
        Assert.Equal("200000", AppPreferences.Load(path).Host[SpendingGate.PerDayKey]);

        live.Spend(new CharacterKey(1, 2), 1_500);
        page.Refresh(live);
        Assert.Equal("Purchases: 1,500 / 200,000", page.Text);

        page.ToggleCommand.Execute(null);
        Assert.True(live.IsCut);
        Assert.Equal("Spending cut", page.Text);

        page.ToggleCommand.Execute(null);
        page.PerDay = null;
        Assert.Equal((false, 0), (live.IsCut, live.PerDay));
    }

    [Fact]
    public void WhatTheHostRunsWithIsShownUnlessThePageChangedMeanwhile()
    {
        var page = new SpendingViewModel(new Localizer(Localizer.English), null, new SpendingGate(_time));

        page.Refresh(new SpendingGate(_time) { PerDay = 5, PerSession = 4 });
        Assert.Equal((5m, 4m), (page.PerDay, page.PerSession));

        var live = new SpendingGate(_time) { PerDay = 5 };

        page = new SpendingViewModel(new Localizer(Localizer.English), null, new SpendingGate(_time)) { PerDay = 7 };
        page.Refresh(live);
        Assert.Equal(7, live.PerDay);
    }
}
