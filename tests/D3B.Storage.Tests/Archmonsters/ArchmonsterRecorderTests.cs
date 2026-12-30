using D3B.Bot.Archmonsters;
using D3B.Data.Tests;
using D3B.Storage.Archmonsters;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Archmonsters;

public sealed class ArchmonsterRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task WhereAnArchmonsterWasLastSeenIsKnownFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        var seen = new ArchmonsterSighting(4_500, 191_104_002, new DateTimeOffset(2026, 12, 30, 21, 0, 0, TimeSpan.Zero), 60, 4);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var sightings = first.Services.GetRequiredService<ArchmonsterSightings>();

            sightings.Note(seen with { MapId = 191_104_000, At = seen.At.AddHours(-1) });
            sightings.Note(seen);
            await first.Services.GetRequiredService<ArchmonsterRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();

        Assert.Equal(seen, next.Services.GetRequiredService<ArchmonsterSightings>().LastOf(4_500));
    }
}
