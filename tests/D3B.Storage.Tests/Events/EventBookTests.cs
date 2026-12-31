using D3B.Bot.Localization;
using D3B.Data.Tests;
using D3B.Storage.Events;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Events;

/// <summary>What happened while D3B ran, as the database keeps it (D759).</summary>
public sealed class EventBookTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static KeptEvent Happened(EventKind kind, string activity = "Larves", long character = 7, int map = 0)
    {
        return new KeptEvent { Kind = kind, AccountId = 1, CharacterId = character, Name = "Someone", Activity = activity, Reason = map is 0 ? null : RunReason.Of(new GameText(LocalizedText.Invariant("No way to {0}"), [GameTextValue.Map(map)])) };
    }

    [Fact]
    public async Task TheSameThingAgainWithinAQuarterOfAnHourIsTheSameEvent()
    {
        await using var storage = await new TestStorage(_directory.Combine("d3b.db")).StartedAsync();
        var book = storage.Services.GetRequiredService<EventBook>();

        Assert.True(book.Note(Happened(EventKind.Failed, map: 5)));

        // Fourteen minutes after the last each time: it never stops, and says it once.
        for (var again = 0; again < 4; again++)
        {
            storage.Time.Advance(TimeSpan.FromMinutes(14));
            Assert.False(book.Note(Happened(EventKind.Failed, map: 5)));
        }

        Assert.Equal(5, Assert.Single(book.Events).Count);

        // Another cause, another character and another activity are each their own.
        Assert.True(book.Note(Happened(EventKind.Failed, map: 6)));
        Assert.True(book.Note(Happened(EventKind.Failed, map: 5, character: 8)));
        Assert.True(book.Note(Happened(EventKind.Failed, "Bois", map: 5)));
        storage.Time.Advance(EventBook.Repeat);
        Assert.True(book.Note(Happened(EventKind.Failed, map: 5)));
        Assert.Equal(5, book.Events.Length);
    }

    [Fact]
    public async Task AProblemIsSettledByHandOrByTheActivityEndingWell()
    {
        await using var storage = await new TestStorage(_directory.Combine("d3b.db")).StartedAsync();
        var book = storage.Services.GetRequiredService<EventBook>();

        book.Note(Happened(EventKind.Failed));
        book.Note(Happened(EventKind.Failed, "Bois"));
        book.Note(Happened(EventKind.LevelUp));

        Assert.Equal(2, book.Events.Count(one => one.IsOpen));

        book.Note(Happened(EventKind.Done));

        Assert.Equal("Bois", Assert.Single(book.Events, one => one.IsOpen).Activity);

        book.Solve(one => one.Activity == "Bois");

        Assert.DoesNotContain(book.Events, one => one.IsOpen);

        // Settled too soon: it comes back open, still without another alert.
        Assert.False(book.Note(Happened(EventKind.Failed, "Bois")));
        Assert.True(Assert.Single(book.Events, one => one.IsOpen).Count is 2);
    }

    [Fact]
    public async Task TheEventsAreKeptNinetyDaysFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var book = storage.Services.GetRequiredService<EventBook>();

            // The clock of the next storage starts where this one's did: what is noted first is then old.
            storage.Time.Advance(TimeSpan.FromDays(1));
            book.Note(Happened(EventKind.Failed, map: 5));
            book.Note(Happened(EventKind.ToConfirm, ""));
            book.MarkRead();
            await book.WrittenAsync();
        }

        await using (var storage = await new TestStorage(path).StartedAsync())
        {
            var book = storage.Services.GetRequiredService<EventBook>();
            var kept = book.Events.Single(one => one.Kind is EventKind.Failed);

            Assert.True(kept.IsRead && kept.IsOpen && kept.IsLike(Happened(EventKind.Failed, map: 5)));

            // The questions on the prices are asked again (D757): none stays open.
            Assert.False(book.Events.Single(one => one.Kind is EventKind.ToConfirm).IsOpen);

            storage.Time.Advance(TimeSpan.FromDays(EventBook.MostDays + 2));
            await book.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Empty(book.Events);
            await book.WrittenAsync();
        }
    }
}
