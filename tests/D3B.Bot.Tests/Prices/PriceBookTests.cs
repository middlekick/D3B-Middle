using System.Collections.Frozen;
using D3B.Bot.Prices;

namespace D3B.Bot.Tests.Prices;

public sealed class PriceBookTests
{
    private const int Read = 303;
    private const int Averaged = 473;
    private const int Absurd = 468;

    private static readonly DateOnly _day = new(2026, 12, 29);
    private static readonly DateTimeOffset _noon = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private static PriceBook Book()
    {
        var book = new PriceBook();

        book.Learn(_day, new Dictionary<int, long> { [Read] = 100, [Averaged] = 40, [Absurd] = 5 }.ToFrozenDictionary());

        return book;
    }

    [Fact]
    public void APriceReadInTheAuctionHouseStandsForTheAverageOnceSettledUnlessItIsAbsurd()
    {
        var book = Book();
        IReadOnlyDictionary<int, MarketPrice>? learned = null;

        book.MarketLearned += (_, read) => learned = read;
        book.NoteMarket(Read, new MarketPrice(_noon, [90, 850, 8_100, 0]));
        book.NoteMarket(Absurd, new MarketPrice(_noon, [5_000, 0, 0, 0]));

        Assert.Equal((100, _noon), (book.Prices[Read], book.ReadAt(Read)));

        book.SettleMarket();

        // The cheapest lot, of 100: 81 each.
        Assert.Equal((81, 40, 5), (book.Prices[Read], book.Prices[Averaged], book.Prices[Absurd]));
        Assert.Equal(100, book.Averages[Read]);
        Assert.Equal(2, learned!.Count);
        Assert.NotNull(book.MarketOf(Read));
        Assert.Null(book.MarketOf(Absurd));
        Assert.Null(book.MarketOf(Averaged));
    }

    [Fact]
    public void AnOldReadingGivesWayToTheAverage()
    {
        var book = Book();

        book.RememberMarket(new Dictionary<int, MarketPrice> { [Read] = new(_noon, [90, 0, 0, 0]) });
        Assert.Equal(90, book.Prices[Read]);

        book.Learn(_day.AddDays(PriceBook.MarketDays + 1), book.Averages);
        Assert.Equal(100, book.Prices[Read]);
        Assert.Null(book.MarketOf(Read));
    }
}
