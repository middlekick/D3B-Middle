using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Data.Tests;
using D3B.Storage.Crafts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Crafts;

public sealed class CraftRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task CraftsAreKeptInOrderFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        CraftMade[] made = [new(new CharacterKey(1, 2), 401, 468, 487, 28, 58, 487, DateTimeOffset.UtcNow), new(new CharacterKey(1, 2), 401, 468, 1, 0, 0, 0, DateTimeOffset.UtcNow)];

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            foreach (var craft in made)
                first.Services.GetRequiredService<CraftBook>().Note(craft);

            await first.Services.GetRequiredService<CraftRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();

        Assert.Equal(made, next.Services.GetRequiredService<CraftBook>().All);
    }
}
