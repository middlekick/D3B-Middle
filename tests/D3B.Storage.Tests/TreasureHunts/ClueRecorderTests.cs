using D3B.Bot.TreasureHunts;
using D3B.Data.Tests;
using D3B.Storage.TreasureHunts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.TreasureHunts;

public sealed class ClueRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task AClueFoundOnAMapIsKnownThereFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var clues = first.Services.GetRequiredService<ClueBook>();

            clues.Learn(852, 191_104_002);
            clues.Learn(852, 191_104_002);
            clues.Learn(852, 191_104_000);
            await first.Services.GetRequiredService<ClueRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<ClueBook>();

        Assert.True(known.IsOn(852, 191_104_002));
        Assert.True(known.IsOn(852, 191_104_000));
        Assert.False(known.IsOn(853, 191_104_002));

        // Known from the run before: learned again, it is not written twice.
        known.Learn(852, 191_104_002);
        await next.Services.GetRequiredService<ClueRecorder>().WrittenAsync();
        Assert.False(known.Remember(852, 191_104_002));
    }
}
