using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.Bot.Activities;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.ViewModels;

/// <summary>The failures of the same cause a run gives up at, set on the settings page (D768).</summary>
[UiThread]
public sealed class GiveUpSettingsTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();
    private readonly TemporaryDirectory _directory = new();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    [Fact]
    public async Task TheBotsGiveUpAtTheNumberSetOnThePageAtOnceAndTheAppRemembersItForTheHost()
    {
        using var host = TestHosts.Of(_play);
        var bots = host.Services.GetRequiredService<Bots>();
        var main = new MainViewModel(await TestHosts.RunningAsync(host), new Localizer(Localizer.English), AppPreferences.Load(_directory.Combine("app.json")));

        main.Refresh();

        var settings = main.Settings;

        Assert.Equal(3m, settings.GiveUpAfter);

        settings.GiveUpAfter = 5m;
        settings.GiveUpAfter = null;

        Assert.Equal(5, bots.Restarts.SameCause);
        Assert.Equal("5", AppPreferences.Load(_directory.Combine("app.json")).Host[ActivityRestarts.SameCauseKey]);

        settings.GiveUpAfter = 5m;
        settings.ResetGiveUpAfterCommand.Execute(null);

        Assert.Equal(3, bots.Restarts.SameCause);
        Assert.DoesNotContain(ActivityRestarts.SameCauseKey, AppPreferences.Load(_directory.Combine("app.json")).Host.Keys);
    }
}
