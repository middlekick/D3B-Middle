using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Runs;

public sealed class RunRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static JobExperiencesEvent Lumberjack(int level, long experience)
    {
        return new JobExperiencesEvent { Jobs = { new JobExperience { JobId = 2, Level = level, Experience = experience, LevelFloor = 0, NextLevelFloor = 10_000 } } };
    }

    private static FightResult Result(FightOutcome outcome, long experience, long kamas, int ashes = 0)
    {
        return new FightResult
        {
            Outcome = outcome,
            Fighter = new FightResultFighter
            {
                FighterId = TestPlay.CharacterId,
                Character = new FightResultCharacter { Data = { new FightResultData { Experience = new FightExperience { Gained = experience } } } },
            },
            Loot = new FightLoot { Kamas = kamas, Objects = { new FightLootObjects { Objects = { new FightLootObject { ItemId = 303, Quantity = ashes } } } } },
        };
    }

    [Fact]
    public async Task ARunIsKeptAsItGoesAndOnceOverWithWhatItBroughtAndTheExperienceGained()
    {
        var path = _directory.Combine("d3b.db");
        var cancellation = TestContext.Current.CancellationToken;

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var (connection, bot) = await storage.Play.EnterAsync(300);
            var recorder = storage.Services.GetRequiredService<RunRecorder>();
            var book = storage.Services.GetRequiredService<RunBook>();
            var activity = new CountingActivity();

            connection.Server(Lumberjack(10, 1_000));
            await bot.ProcessedAsync();

            var run = bot.StartActivity(activity, "Ortie");

            await recorder.PollAsync(cancellation);

            var begun = Assert.Single(book.Runs);

            Assert.Equal(("Ortie", "CountingActivity", null, 0), (begun.Title, begun.Activity, begun.Outcome, begun.Items.Count));

            // Banked: written at once, with the experience gained since the run began.
            activity.Figures = new ActivityStatistics
            {
                Items = ImmutableDictionary<int, long>.Empty.Add(303, 12),
                Banks = 1,
                Fights = ImmutableDictionary<FightKind, int>.Empty.Add(FightKind.Protector, 1),
            };
            connection.Server(Lumberjack(11, 1_800));
            await bot.ProcessedAsync();
            await recorder.PollAsync(cancellation);

            var banked = Assert.Single(book.Runs);

            Assert.Equal(12, banked.Items[303]);
            Assert.Equal((1, 1, 0), (banked.Banks, banked.Protectors, banked.Aggressions));
            Assert.Equal([new RunJob(2, 10, 11, 800)], banked.Jobs);

            run.Stop();
            await run.Completion;
            await recorder.PollAsync(cancellation);

            var over = Assert.Single(book.Runs);

            Assert.Equal(ActivityOutcome.Stopped, over.Outcome);
            Assert.NotNull(over.EndedAt);
            Assert.Equal("Arrêté par toi.", Said(over.Reasons[0]));
        }

        // Read back from the database at the next run's start.
        await using var next = await new TestStorage(path).StartedAsync();
        var kept = Assert.Single(next.Services.GetRequiredService<RunBook>().Runs);

        Assert.Equal((ActivityOutcome.Stopped, 12L, 800L), (kept.Outcome, kept.Items[303], kept.Jobs.Single().Experience));
        Assert.Equal(TestPlay.SubAreaId, kept.SubAreaId);
    }

    [Fact]
    public async Task ARunCutBeforeItsEndIsClosedAsTheDatabaseOpensAgain()
    {
        var path = _directory.Combine("d3b.db");
        var cancellation = TestContext.Current.CancellationToken;

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var contexts = storage.Services.GetRequiredService<IDbContextFactory<StorageContext>>();
            await using var context = await contexts.CreateDbContextAsync(cancellation);
            var at = new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

            context.Runs.Add(new RunRecord
            {
                StartedAt = at,
                LastAt = at.AddHours(2),
                Reasons = [RunReason.Of(GameText.Of(LocalizedText.Invariant("Left {0} aside"), GameTextValue.Item(303)))],
            });
            await context.SaveChangesAsync(cancellation);
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var kept = Assert.Single(next.Services.GetRequiredService<RunBook>().Runs);

        Assert.Equal((ActivityOutcome.Stopped, kept.LastAt), (kept.Outcome!.Value, kept.EndedAt!.Value));
        Assert.Equal(["D3B a été fermé ou coupé avant la fin de la session.", "Left {0} aside"], kept.Reasons.Select(Said));
        Assert.Equal(GameTextValue.Item(303), Assert.Single(kept.Reasons[1].Values));
    }

    private static string Said(RunReason reason)
    {
        return reason.In(CultureInfo.GetCultureInfo("fr")).Format.In(CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task ARunTellsWhatItsTimeWentToAndTheSettingsItBeganWith()
    {
        var path = _directory.Combine("d3b.db");
        var cancellation = TestContext.Current.CancellationToken;

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var (connection, bot) = await storage.Play.EnterAsync(300);
            var recorder = storage.Services.GetRequiredService<RunRecorder>();
            var run = bot.StartActivity(new CountingActivity(), "Bouftous", """{"MostMonsters":4}""");

            await recorder.PollAsync(cancellation);
            connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
            await bot.ProcessedAsync();
            storage.Time.Advance(TimeSpan.FromSeconds(30));
            await recorder.PollAsync(cancellation);

            // The computer slept: an hour of fight nobody fought.
            storage.Time.Advance(TimeSpan.FromHours(1));
            await recorder.PollAsync(cancellation);

            run.Stop();
            await run.Completion;
            await recorder.PollAsync(cancellation);
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var kept = Assert.Single(next.Services.GetRequiredService<RunBook>().Runs);

        Assert.Equal((30L, 3_600L), (kept.Times[(int)RunPhase.Fight], kept.Times[(int)RunPhase.Wait]));
        Assert.Equal(30.0 / 3_630, kept.ShareOf(RunPhase.Fight)!.Value, 6);
        Assert.Equal("""{"MostMonsters":4}""", kept.Settings);
    }

    [Fact]
    public async Task ARunKeepsTheFightsItsCharacterWonAndLostItsDeathsAndTheExperienceAndKamasTheyGave()
    {
        var path = _directory.Combine("d3b.db");
        var cancellation = TestContext.Current.CancellationToken;

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var (connection, bot) = await storage.Play.EnterAsync(300);
            var recorder = storage.Services.GetRequiredService<RunRecorder>();
            var run = bot.StartActivity(new CountingActivity(), "Bouftous");

            await recorder.PollAsync(cancellation);

            connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
            connection.Server(new FightEndEvent { Results = { Result(FightOutcome.Won, 1_250, 40, ashes: 7) } });
            connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
            connection.Server(new FightEndEvent { Results = { Result(FightOutcome.Lost, 0, 0) } });
            await bot.ProcessedAsync();

            run.Stop();
            await run.Completion;
            await recorder.PollAsync(cancellation);
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var kept = Assert.Single(next.Services.GetRequiredService<RunBook>().Runs);

        // The items come from the run's fights, though its activity says nothing of them (D697).
        Assert.Equal(7, kept.Items[303]);
        Assert.Equal((1, 1, 0, 1_250L, 40L), (kept.FightsWon, kept.FightsLost, kept.Deaths, kept.Experience, kept.Kamas));
    }

    [Fact]
    public async Task ARunKeepsItsServerWhatItsItemsWereWorthAtItsEndAndWhatItHadBroughtAsEachHourBegan()
    {
        var cancellation = TestContext.Current.CancellationToken;

        await using var storage = await new TestStorage(_directory.Combine("d3b.db")).StartedAsync();
        var (_, bot) = await storage.Play.EnterAsync(300, account: TestPlay.Account with { ServerId = 291 });
        var recorder = storage.Services.GetRequiredService<RunRecorder>();
        var book = storage.Services.GetRequiredService<RunBook>();
        var prices = storage.Services.GetRequiredService<PriceBook>();
        var day = DateOnly.FromDateTime(storage.Time.GetLocalNow().Date);
        var activity = new CountingActivity { Figures = Brought(12) };

        // The other server's prices, learned last, are the ones that show.
        prices.Learn(day, new Dictionary<int, long> { [303] = 100 }.ToFrozenDictionary(), 291);
        prices.Learn(day, new Dictionary<int, long> { [303] = 7 }.ToFrozenDictionary(), 293);

        var run = bot.StartActivity(activity, "Ortie");

        await recorder.PollAsync(cancellation);
        Assert.Empty(Assert.Single(book.Runs).Marks);

        storage.Time.Advance(TimeSpan.FromHours(1));
        await recorder.PollAsync(cancellation);
        activity.Figures = Brought(20);
        prices.Learn(day, new Dictionary<int, long> { [303] = 90 }.ToFrozenDictionary(), 291);
        run.Stop();
        await run.Completion;
        await recorder.PollAsync(cancellation);
        prices.Learn(day, new Dictionary<int, long> { [303] = 1 }.ToFrozenDictionary(), 291);
        await recorder.PollAsync(cancellation);

        var kept = Assert.Single(book.Runs);

        Assert.Equal(291, kept.ServerId);
        Assert.Equal(new() { [303] = 90 }, kept.Prices);
        Assert.False(kept.ArePricesRebuilt);
        Assert.Equal(12, Assert.Single(kept.Marks).Items[303]);
        Assert.Equal(20, kept.Items[303]);
    }

    [Fact]
    public async Task OldRunsLearnTheirServerOnceTheirCharacterIsBackAndAWriteReadsNoOtherRunAgain()
    {
        var cancellation = TestContext.Current.CancellationToken;

        await using var storage = await new TestStorage(_directory.Combine("d3b.db")).StartedAsync();
        var recorder = storage.Services.GetRequiredService<RunRecorder>();
        var book = storage.Services.GetRequiredService<RunBook>();
        var prices = storage.Services.GetRequiredService<PriceBook>();
        var now = storage.Time.GetUtcNow();
        var yesterday = now.AddDays(-1);

        await using (var context = await storage.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation))
        {
            context.Runs.AddRange(Old(TestPlay.CharacterId, yesterday), Old(TestPlay.CharacterId, now.AddDays(-90)), Old(TestPlay.CharacterId + 1, yesterday));
            await context.SaveChangesAsync(cancellation);
        }

        await book.LoadAsync(cancellation);

        // Kept before servers were told apart: those of the only server known.
        prices.Remember(DateOnly.FromDateTime(yesterday.Date), new Dictionary<int, long> { [303] = 55 }.ToFrozenDictionary());

        var other = book.Runs.Single(run => run.CharacterId != TestPlay.CharacterId);

        await storage.Play.EnterAsync(300, account: TestPlay.Account with { ServerId = 291 });
        await recorder.PollAsync(cancellation);

        var own = book.Runs.Where(run => run.CharacterId == TestPlay.CharacterId).ToList();

        Assert.All(own, run => Assert.Equal(291, run.ServerId));
        Assert.Equal((55L, true), (own[0].Prices![303], own[0].ArePricesRebuilt));
        Assert.Null(own[1].Prices);
        Assert.Null(other.ServerId);

        // The very same object: it was not read again for the two others.
        Assert.Same(other, book.Runs.Single(run => run.CharacterId != TestPlay.CharacterId));

        static RunRecord Old(long character, DateTimeOffset at)
        {
            return new RunRecord { AccountId = TestPlay.AccountId, CharacterId = character, StartedAt = at, LastAt = at, EndedAt = at, Outcome = ActivityOutcome.Stopped, Items = new() { [303] = 2 } };
        }
    }

    private static ActivityStatistics Brought(long ashes)
    {
        return new ActivityStatistics { Items = ImmutableDictionary<int, long>.Empty.Add(303, ashes) };
    }

    private sealed class CountingActivity : BotActivity
    {
        private ActivityStatistics? _figures;

        public override ActivityStatistics? Statistics => Volatile.Read(ref _figures);

        public ActivityStatistics? Figures
        {
            get => Volatile.Read(ref _figures);
            set => Volatile.Write(ref _figures, value);
        }

        public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);

            return true;
        }
    }
}
