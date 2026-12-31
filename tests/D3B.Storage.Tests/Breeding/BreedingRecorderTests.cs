using D3B.Bot.Breeding;
using D3B.Data.Mounts;
using D3B.Data.Tests;
using D3B.Storage.Breeding;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Breeding;

public sealed class BreedingRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task AnAccountsMountsAreKeptFromOneRunToTheNextAsLastRead()
    {
        var path = _directory.Combine("d3b.db");
        var mount = new OwnedMount("a", 33_063, 12, true, false, false, 1, 2, 3, -4, 5);
        var reading = new PaddockReading(DateTimeOffset.UnixEpoch, 1, [PaddockGauge.Trough]);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var book = first.Services.GetRequiredService<BreedingBook>();

            book.Note(7, 401, known => known.With(5, [mount with { Id = "old" }], isWhole: true));
            book.Note(7, 401, known => known.With(5, [mount], isWhole: true) with { At = DateTimeOffset.UnixEpoch, Paddocks = known.Paddocks.SetItem(5, reading) });
            await first.Services.GetRequiredService<BreedingRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var kept = next.Services.GetRequiredService<BreedingBook>().Of(7)!;

        Assert.Equal((401, DateTimeOffset.UnixEpoch), (kept.ServerId, kept.At));
        Assert.Equal(mount, Assert.Single(kept.Mounts).Value);
        Assert.Equal((5, reading.At, 1, PaddockGauge.Trough), (kept.Paddocks.Single().Key, kept.Paddocks[5].At, kept.Paddocks[5].Count, Assert.Single(kept.Paddocks[5].Active)));
    }
}
