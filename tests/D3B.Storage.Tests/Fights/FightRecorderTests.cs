using System.Collections.Immutable;
using D3B.Bot.Fights;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage.Fights;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Fights;

/// <summary>The fights told in detail, kept from one run to the next (D803).</summary>
public sealed class FightRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task ADefeatIsReadBackWholeForGoodAndAVictoryForAMonth()
    {
        var path = _directory.Combine("d3b.db");
        FightReport lost;
        FightReport won;

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var old = first.Time.GetUtcNow() - FightRecorder.WonKept - TimeSpan.FromDays(1);

            lost = new FightReport(Guid.NewGuid(), new(1, 2), 295, old, FightOutcome.Lost)
            {
                FightId = 4,
                MapId = 191_104_002,
                DungeonId = 50,
                Rounds = 7,
                Lasted = TimeSpan.FromMinutes(4),
                IsPlayed = true,
                LifeAtStart = 3_000,
                Allies = [new FightReportAlly(2, null, 4_000) { DiedOn = 7, KilledBy = 147 }],
                Foes = [new FightReportFoe(147, true, 900, 2_000)],
                Losses = [new FightReportLoss(7, 147, 2, 3_000)],
                Waiting = new Dictionary<int, int> { [12] = 3 }.ToImmutableSortedDictionary(),
            };
            won = lost with { Id = Guid.NewGuid(), Outcome = FightOutcome.Won, At = first.Time.GetUtcNow() };

            var reports = first.Services.GetRequiredService<FightReports>();

            reports.Note(lost);
            reports.Note(won);
            reports.Note(won with { Id = Guid.NewGuid(), At = old });
            await first.Services.GetRequiredService<FightRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var read = next.Services.GetRequiredService<FightReports>().All;

        Assert.Equal(new[] { lost.Id, won.Id }.Order(), read.Keys.Order());

        var back = read[lost.Id];

        Assert.Equal(lost.Allies, back.Allies);
        Assert.Equal(lost.Foes, back.Foes);
        Assert.Equal(lost.Losses, back.Losses);
        Assert.Equal(lost.Waiting, back.Waiting);
        Assert.Equal(lost with { Allies = back.Allies, Foes = back.Foes, Losses = back.Losses, Waiting = back.Waiting }, back);
    }
}
