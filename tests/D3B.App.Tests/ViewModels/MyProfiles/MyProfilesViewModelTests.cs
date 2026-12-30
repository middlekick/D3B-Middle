using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.MyProfiles;
using D3B.Studio.Tests.Behaviors;

namespace D3B.App.Tests.ViewModels.MyProfiles;

[UiThread]
public sealed class MyProfilesViewModelTests : IAsyncDisposable
{
    private readonly TestStore _store = new();
    private readonly Localizer _localizer = new(Localizer.English);

    private static MyProfilesViewModel Opened(MainViewModel main)
    {
        main.Refresh();
        main.ShowProfiles();
        main.Refresh();

        return main.MyProfiles;
    }

    public ValueTask DisposeAsync()
    {
        return _store.DisposeAsync();
    }

    [Fact]
    public async Task TheProfilesAreGroupedByActivityThenByFolderAndMoveToOne()
    {
        await _store.OpenedAsync();

        var ct = TestContext.Current.CancellationToken;

        await _store.Assets.SaveProfileAsync("Lumberjack", TestStore.HarvestId, "{}", ct);
        await _store.Assets.SaveProfileAsync("Stroll", TestStore.StrollId, "{}", ct);

        var page = Opened(new MainViewModel(await TestHosts.RunningAsync(_store.Host), _localizer));

        Assert.Equal(["Lumberjack", "Stroll"], page.Groups.SelectMany(group => group.Cards).Select(card => card.Name));
        Assert.Equal(2, page.Groups.Count);

        // Nobody is connected: nothing starts, and the card says it was never played.
        var card = page.Groups[0].Cards[0];

        Assert.Equal((false, "Never played", ""), (card.Start.CanExecute(null), card.Played, card.Rate));

        page.FolderName = "Kamas";
        await page.MakeFolderCommand.ExecuteAsync(null);

        Assert.True(page.IsByFolder);
        Assert.Equal(["Kamas", "Not sorted"], page.Groups.Select(group => group.Name));
        Assert.True(page.Groups[0].IsEmpty);

        var move = Assert.Single(page.Groups[1].Cards[0].Folders);

        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)move.Command).ExecuteAsync(null);
        page.Refresh(null);

        Assert.Equal([("Kamas", 1), ("Not sorted", 1)], page.Groups.Select(group => (group.Name, group.Count)));
        Assert.Null(page.Groups[0].Remove);

        page.Filter = "stroll";

        Assert.Equal(["Stroll"], page.Groups.SelectMany(group => group.Cards).Select(found => found.Name));
    }
}
