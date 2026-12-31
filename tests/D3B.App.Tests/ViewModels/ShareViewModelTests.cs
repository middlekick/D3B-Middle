using System.Collections.Frozen;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Prices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels;

/// <summary>Prices given to a friend in a file and taken by them (D720).</summary>
public sealed class ShareViewModelTests : IDisposable
{
    private const int Item = 303;
    private const int Server = 401;

    private readonly TemporaryDirectory _directory = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    public void Dispose()
    {
        _directory.Dispose();
    }

    // A player's own D3B, whose game says the item's average is 100.
    private (ShareViewModel Share, PriceBook Prices) Player(string name)
    {
        var prices = new PriceBook();
        var share = new ShareViewModel(new Localizer(Localizer.French));

        prices.Learn(DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime), new Dictionary<int, long> { [Item] = 100 }.ToFrozenDictionary(), Server);
        share.Refresh(new ServiceCollection()
            .AddSingleton(prices)
            .AddSingleton(new CrushBook())
            .AddSingleton<TimeProvider>(_time)
            .AddSingleton(new ShareFolder(new StorageSettings { Path = _directory.Combine(name, "d3b.db") }, prices, _time))
            .BuildServiceProvider());

        return (share, prices);
    }

    [Fact]
    public async Task WhatOneExportsTheOtherImportsUnderANameThenRemoves()
    {
        var file = _directory.Combine("given.json");
        var (giver, read) = Player("giver");
        var (taker, prices) = Player("taker");

        giver.PickExport = _ => Task.FromResult<string?>(file);
        taker.PickImport = () => Task.FromResult<IReadOnlyList<string>>([file]);

        // Nothing read: no file.
        await giver.ExportCommand.ExecuteAsync(null);
        Assert.True(giver.HasMessage);
        Assert.False(File.Exists(file));

        read.RememberMarket(new Dictionary<int, MarketPrice> { [Item] = new(_time.GetUtcNow(), [80, 0, 0, 0]) }, Server);
        await giver.ExportCommand.ExecuteAsync(null);
        taker.From = "Léo";
        await taker.ImportCommand.ExecuteAsync(null);

        Assert.Equal(80, prices.Prices[Item]);
        Assert.Equal("Léo", Assert.Single(taker.Sources).Name);
        Assert.Equal("", taker.From);

        await File.WriteAllTextAsync(file, "{}", TestContext.Current.CancellationToken);
        taker.From = "Léo";
        await taker.ImportCommand.ExecuteAsync(null);
        Assert.Contains("given.json", taker.Message, StringComparison.Ordinal);
        Assert.Equal(80, prices.Prices[Item]);

        taker.Sources[0].RemoveCommand.Execute(null);
        Assert.Equal(100, prices.Prices[Item]);
        Assert.False(taker.HasSources);
    }
}
