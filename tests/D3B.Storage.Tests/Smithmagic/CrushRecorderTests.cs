using System.Collections.Immutable;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Data.Tests;
using D3B.Storage.Prices;
using D3B.Storage.Smithmagic;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Smithmagic;

public sealed class CrushRecorderTests : IDisposable
{
    private static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task ItemsCrushedAreKeptInOrderFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        var lines = ImmutableSortedDictionary<int, int>.Empty.Add(125, 45);
        var runes = ImmutableSortedDictionary<int, int>.Empty.Add(1_523, 2);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var book = first.Services.GetRequiredService<CrushBook>();

            book.Note(new Crush(401, 2_478, 10, _now, 1, lines, 140, 160, runes, 20, 50));
            book.Note(new Crush(401, 2_478, 10, _now, 2, lines, null, null, runes, 20, 0));
            await first.Services.GetRequiredService<CrushRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var all = next.Services.GetRequiredService<CrushBook>().All;

        Assert.Equal([150, null], all.Select(crush => crush.Percent));
        Assert.Equal([-30L, null], all.Select(crush => crush.Gain));
        Assert.Equal((401, _now, 45, 2), (all[0].ServerId, all[0].At, all[0].Lines[125], all[0].Runes[1_523]));
    }

    [Fact]
    public async Task TheRunesPutAreKeptInOrderFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        var before = ImmutableSortedDictionary<int, int>.Empty.Add(125, 45);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var runes = first.Services.GetRequiredService<RuneLog>();

            runes.Note(new RuneAttempt(401, 2_478, 5, 1_523, _now, before, before.SetItem(125, 50), 10) { Pool = 2, Power = 2.5 });
            runes.Note(new RuneAttempt(401, 2_478, 5, 0, _now, before, before, 0));
            await first.Services.GetRequiredService<RuneRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var all = next.Services.GetRequiredService<RuneLog>().All;

        Assert.Equal([1_523, 0], all.Select(rune => rune.RuneId));
        Assert.Equal((125, 5), Assert.Single(all[0].Changes()));
        Assert.Equal((401, 2_478, 5, _now, 10, 2, 2.5), (all[0].ServerId, all[0].ItemId, all[0].Uid, all[0].At, all[0].Price, all[0].Pool, all[0].Power));
        Assert.Empty(all[1].Changes());
    }

    [Fact]
    public async Task WhatOthersGaveIsKeptBesideTheDatabaseUntilRemoved()
    {
        var path = _directory.Combine("d3b.db");
        Assert.Equal("Léo -2", ShareFolder.NameOf(" ..\\Léo/: -2 "));
        Assert.Equal("", ShareFolder.NameOf("../"));

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var file = new ShareFile(ShareFile.FormatVersion, [new PriceEntry(401, 303, 1, 80, first.Time.GetUtcNow())], []).Write();
            var shared = first.Services.GetRequiredService<ShareFolder>();

            Assert.Null(shared.Put("Léo", "no"u8));
            Assert.Single(shared.Put("Léo", file)!.Prices);
            Assert.Single(shared.Put("Zoé", file)!.Prices);
            shared.Remove("Zoé");
        }

        await using var next = await new TestStorage(path).StartedAsync();

        Assert.Equal("Léo", Assert.Single(next.Services.GetRequiredService<PriceBook>().Shared.Sources).Key);
        Assert.Single(Directory.GetFiles(_directory.Combine(ShareFolder.Name)));
    }
}
