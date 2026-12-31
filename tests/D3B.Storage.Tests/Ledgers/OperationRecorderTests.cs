using D3B.Bot.Ledgers;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Storage.Ledgers;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Ledgers;

/// <summary>The ledger as the database keeps it (D741).</summary>
public sealed class OperationRecorderTests : IDisposable
{
    private static readonly DateTimeOffset _at = new(2026, 12, 31, 10, 5, 0, TimeSpan.Zero);

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static KamasOperation Operation(string key, KamasNature nature, long amount, long? purse = null, int minutes = 0)
    {
        return new KamasOperation(key, _at.AddMinutes(minutes), TestPlay.Key, 291, nature, amount) { Purse = purse, Quantity = 1 };
    }

    [Fact]
    public async Task AnOperationIsKeptOnceWithItsRunAndTheFightsOfAnHourTogether()
    {
        var path = _directory.Combine("d3b.db");
        var cancellation = TestContext.Current.CancellationToken;

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var (_, bot) = await storage.Play.EnterAsync(300);
            var run = bot.StartActivity(new Bot.Tests.Activities.TestActivity(), "Ortie");
            var kamas = storage.Services.GetRequiredService<KamasBook>();
            var recorder = storage.Services.GetRequiredService<RunRecorder>();
            var book = storage.Services.GetRequiredService<OperationBook>();

            kamas.Note(Operation("a-1", KamasNature.Opening, 0, 1_000));
            kamas.Note(Operation("a-2", KamasNature.Fight, 40, 1_040) with { Run = run });
            kamas.Note(Operation("a-3", KamasNature.Fight, 60, 1_100, 5) with { Run = run });
            kamas.Note(Operation("a-4", KamasNature.Fight, 5, 1_105, 60) with { Run = run });
            kamas.Note(Operation("a-5", KamasNature.Sale, 500));

            // The same again: a key is taken once, in a write as from one to the next.
            kamas.Note(Operation("a-5", KamasNature.Sale, 500));
            await recorder.PollAsync(cancellation);
            kamas.Note(Operation("a-5", KamasNature.Sale, 500));
            kamas.Note(Operation("a-6", KamasNature.Purchase, -80, 1_025, 61));
            await recorder.PollAsync(cancellation);

            Assert.Equal([(KamasNature.Purchase, -80, 1), (KamasNature.Fight, 5, 1), (KamasNature.Fight, 100, 2), (KamasNature.Opening, 0, 1), (KamasNature.Sale, 500L, 1L)], book.Operations.Select(kept => (kept.Nature, kept.Amount, kept.Quantity)).OrderByDescending(kept => kept.Nature is KamasNature.Purchase).ThenBy(kept => kept.Nature is not KamasNature.Fight).ThenBy(kept => kept.Amount));

            var row = Assert.Single(storage.Services.GetRequiredService<RunBook>().Runs);

            Assert.Equal([row.Id], book.Operations.Where(kept => kept.Nature is KamasNature.Fight).Select(kept => kept.RunId!.Value).Distinct());
        }

        // Kept from one run of D3B to the next, the purse too.
        await using var next = await new TestStorage(path).StartedAsync();

        Assert.Equal(5, next.Services.GetRequiredService<OperationBook>().Operations.Count);
        Assert.Equal(1_025, next.Services.GetRequiredService<KamasBook>().PurseOf(TestPlay.Key));
    }

    [Fact]
    public async Task AnExchangeBetweenTwoCharactersOfTheOwnerIsNoGain()
    {
        await using var storage = await new TestStorage(_directory.Combine("d3b.db")).StartedAsync();
        var kamas = storage.Services.GetRequiredService<KamasBook>();
        var book = storage.Services.GetRequiredService<OperationBook>();

        await storage.Play.EnterAsync(300);
        await storage.RecordedAsync();
        kamas.Note(Operation("a-1", KamasNature.Exchange, 100, 1_100) with { PartnerId = TestPlay.CharacterId });
        kamas.Note(Operation("a-2", KamasNature.Exchange, 100, 1_200) with { PartnerId = 999_999 });
        await storage.Services.GetRequiredService<RunRecorder>().PollAsync(TestContext.Current.CancellationToken);

        Assert.Equal([KamasNature.Exchange, KamasNature.OwnExchange], book.Operations.Select(kept => kept.Nature));
    }

    // D751: starting D3B again gives nothing back of the day's limit; the owner's own purchases do not count against it.
    [Fact]
    public async Task WhatTheBotsSpentTodayIsCountedAgainAsD3BStarts()
    {
        var path = _directory.Combine("d3b.db");

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var (_, bot) = await storage.Play.EnterAsync(300);
            var run = bot.StartActivity(new Bot.Tests.Activities.TestActivity(), "Ortie");
            var kamas = storage.Services.GetRequiredService<KamasBook>();
            var now = storage.Play.Time.GetUtcNow();

            kamas.Note(Operation("b-1", KamasNature.Purchase, -80) with { At = now, Run = run });
            kamas.Note(Operation("b-2", KamasNature.Purchase, -500) with { At = now });
            kamas.Note(Operation("b-3", KamasNature.Purchase, -900) with { At = now.AddDays(-1), Run = run });
            await storage.Services.GetRequiredService<RunRecorder>().PollAsync(TestContext.Current.CancellationToken);
        }

        await using var next = await new TestStorage(path).StartedAsync();

        Assert.Equal(80, next.Play.Spending.Today);
    }

    // D754: two sales alike were read as they were made; the history tells them again, one more made while D3B was closed, one from before the ledger.
    [Fact]
    public async Task TheGamesHistoryAddsOnlyTheSalesNotReadYet()
    {
        await using var storage = await new TestStorage(_directory.Combine("d3b.db")).StartedAsync();
        var kamas = storage.Services.GetRequiredService<KamasBook>();
        var book = storage.Services.GetRequiredService<OperationBook>();
        var recorder = storage.Services.GetRequiredService<RunRecorder>();

        kamas.Note(Operation("a-1", KamasNature.Sale, 500));
        kamas.Note(Operation("a-2", KamasNature.Sale, 500, minutes: 30));
        await recorder.PollAsync(TestContext.Current.CancellationToken);

        // Opened twice: nothing is added again.
        for (var opened = 0; opened < 2; opened++)
        {
            kamas.Note(Operation("history-0", KamasNature.Sale, 500, minutes: -60));
            kamas.Note(Operation("history-1", KamasNature.Sale, 500));
            kamas.Note(Operation("history-2", KamasNature.Sale, 500, minutes: 30));
            kamas.Note(Operation("history-3", KamasNature.Sale, 500, minutes: 90));
            kamas.Note(Operation("history-4", KamasNature.Sale, 700, minutes: 10));
            await recorder.PollAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(["history-3", "a-2", "history-4", "a-1"], book.Operations.Select(kept => kept.Key));
    }
}
