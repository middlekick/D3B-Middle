using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Dungeons;
using D3B.Data.Tests;
using D3B.Storage.Dungeons;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Dungeons;

/// <summary>The tries at the dungeons, kept from one run to the next (D774).</summary>
public sealed class DungeonPassRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task ATryIsKeptAsItGoesOnAndReadBackWhole()
    {
        var path = _directory.Combine("d3b.db");
        var start = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var begun = new DungeonPass(Guid.NewGuid(), new(1, 2), 295, 50, start) { IsWhole = true, Rooms = 5 };
        var lost = begun with
        {
            LastAt = start.AddMinutes(20),
            End = DungeonPassEnd.Lost,
            Won = 4,
            Fights = 5,
            Kamas = 1_200,
            Experience = 90_000,
            Items = ImmutableDictionary<int, long>.Empty.Add(311, 4),
            Spent = ImmutableDictionary<int, long>.Empty.Add(1_568, 1),
            Souls = ImmutableDictionary<int, long>.Empty.Add(147, 1),
            SoulItems = [7_010],
            Achievements = 2,
            Party = 3,
            StoppedOn = 191_104_002,
            Detours = 1,
            Reason = ActivityRun.CutShort,
        };

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var passes = first.Services.GetRequiredService<DungeonPasses>();

            passes.Note(begun);
            passes.Note(lost);
            await first.Services.GetRequiredService<DungeonPassRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var read = Assert.Single(next.Services.GetRequiredService<DungeonPasses>().All).Value;

        Assert.Equal(lost.Items, read.Items);
        Assert.Equal(lost.Spent, read.Spent);
        Assert.Equal(lost.Souls, read.Souls);
        Assert.Equal(lost.SoulItems, read.SoulItems);

        // In whichever language it is read.
        Assert.All(["en", "fr", "es"], language => Assert.Equal(lost.Reason!.Format.In(CultureInfo.GetCultureInfo(language)), read.Reason!.Format.In(CultureInfo.GetCultureInfo(language))));
        Assert.Equal(lost with { Items = read.Items, Spent = read.Spent, Souls = read.Souls, SoulItems = read.SoulItems, Reason = read.Reason }, read);
    }
}
