using System.Collections.Immutable;
using System.Text.Json.Nodes;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Routes;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using D3B.Studio.Routes;

namespace D3B.App.Tests.ViewModels;

/// <summary>A route turned round, copied, compared, and how long walking it takes (D808).</summary>
[UiThread]
public sealed class RouteToolsTests : IAsyncDisposable
{
    private readonly TestStore _store = new();
    private readonly Localizer _localizer = new(Localizer.French);
    private readonly Toasts _toasts = new();

    public ValueTask DisposeAsync()
    {
        return _store.DisposeAsync();
    }

    private async Task<RouteEditorViewModel> OpenAsync(RoutesViewModel routes, string id, params RouteAnchor[] anchors)
    {
        await _store.Assets.SaveAsync(new RouteAsset { Id = id, Name = "Trajet " + id, Mode = RouteMode.OneWay, Anchors = [.. anchors] }, TestContext.Current.CancellationToken);

        var editor = routes.OpenRoute(id)!;

        await editor.Planned;

        return editor;
    }

    private async Task<RoutesViewModel> RoutesAsync()
    {
        await _store.OpenedAsync();

        var routes = new RoutesViewModel(_localizer, new Dialogs(), _toasts);

        routes.Use(TestRouteWorld.Services(_store.Assets));

        return routes;
    }

    private static RouteAnchor At(long map, string? action = null)
    {
        return new RouteAnchor { MapId = map, Actions = action is null ? [] : [new NodeCall(action, ImmutableSortedDictionary<string, JsonNode?>.Empty)] };
    }

    [Fact]
    public async Task ARouteIsTurnedRoundWithItsActionsAndUndoneAsOneChange()
    {
        var route = await OpenAsync(await RoutesAsync(), "a", At(1, RouteActions.Harvest), At(2), At(4));

        // 1 to 2, then 2 to 4 through 3: three changes of map.
        Assert.Equal("Environ 0 min 11 s de marche (3 changements de carte), sans les actions", route.WalkText);
        await route.ReverseCommand.ExecuteAsync(null);
        Assert.Equal([4, 2, 1], route.CurrentAnchors.Select(anchor => anchor.MapId));
        Assert.Single(route.CurrentAnchors[2].Actions);
        route.Undo();
        Assert.Equal([1, 2, 4], route.CurrentAnchors.Select(anchor => anchor.MapId));
    }

    [Fact]
    public async Task ARouteThatWorksOneWayOnlyIsNotTurnedRoundAndSaysWhy()
    {
        var routes = await RoutesAsync();
        var door = await OpenAsync(routes, "door", At(1), At(2, RouteActions.Door), At(3));

        await door.ReverseCommand.ExecuteAsync(null);
        Assert.Equal([1, 2, 3], door.CurrentAnchors.Select(anchor => anchor.MapId));
        Assert.Contains("l'étape 2 prend une porte ou un PNJ", _toasts.Recent[^1].Text, StringComparison.Ordinal);

        // A world whose way from 3 to 4 has no way back.
        routes.Use(TestRouteWorld.Services(_store.Assets, [(1, 2), (2, 1), (2, 3), (3, 2), (3, 4)]));

        var oneWay = await OpenAsync(routes, "oneway", At(2), At(3), At(4));

        await oneWay.ReverseCommand.ExecuteAsync(null);
        Assert.Equal([2, 3, 4], oneWay.CurrentAnchors.Select(anchor => anchor.MapId));
        Assert.Contains("aucun chemin ne ramène de l'étape 3 à l'étape 2", _toasts.Recent[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARouteIsCopiedAsItStandsAndComparedWithAnother()
    {
        var routes = await RoutesAsync();

        await OpenAsync(routes, "long", At(1), At(4));

        var route = await OpenAsync(routes, "short", At(1), At(2));

        route.ListRivals();
        ((System.Windows.Input.ICommand)Assert.Single(route.Rivals).Command).Execute(null);

        for (var tries = 0; route.Comparison.Length is 0 && tries < 200; tries++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        Assert.Equal("Trajet long : 0 min 11 s, 3 changements de carte. Celui-ci est plus court de 0 min 07 s.", route.Comparison);

        // What was not saved is copied too, and the route copied is left alone.
        route.Remove(1);
        await route.CopyCommand.ExecuteAsync(null);

        var copy = routes.Open[^1];

        Assert.NotEqual("short", copy.Id);
        Assert.StartsWith("Trajet short", copy.Name, StringComparison.Ordinal);
        Assert.Equal([1], copy.CurrentAnchors.Select(anchor => anchor.MapId));
        Assert.Equal(2, _store.Assets.Find<RouteAsset>("short")!.Anchors.Length);
    }
}
