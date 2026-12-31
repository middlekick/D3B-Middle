using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;

namespace D3B.Bot.Tests.Prices;

/// <summary>The prices given from a player to another in a file, and how far they are believed (D720).</summary>
public sealed class ShareFileTests
{
    private const int Item = 303;
    private const int Server = 401;

    private static readonly DateTimeOffset _now = new(2026, 12, 31, 12, 34, 56, TimeSpan.Zero);

    private static ShareFile Saying(params PriceEntry[] prices)
    {
        return new ShareFile(ShareFile.FormatVersion, prices, []);
    }

    private static PriceEntry At(long price, int lot = 1, int server = Server)
    {
        return new PriceEntry(server, Item, lot, price, _now.AddHours(-1));
    }

    private static PriceBook Book(long average = 100)
    {
        var book = new PriceBook();

        book.Learn(DateOnly.FromDateTime(_now.UtcDateTime), average is 0 ? FrozenDictionary<int, long>.Empty : new Dictionary<int, long> { [Item] = average }.ToFrozenDictionary(), Server);

        return book;
    }

    [Fact]
    public void AFileHoldsServerItemLotPriceAndDateAndNothingElse()
    {
        var book = Book();
        var crushes = new CrushBook();

        book.NoteMarket(Item, new MarketPrice(_now, [90, 850, 0, 0]), Server);
        book.NoteMarket(Item, new MarketPrice(_now, [70, 0, 0, 0]));
        book.NoteMarket(473, new MarketPrice(_now.AddDays(-PriceBook.MarketDays), [5, 0, 0, 0]), Server);
        book.SettleMarket();
        book.Shared.Put("someone", Saying(new PriceEntry(Server, 999, 1, 5, _now)));
        crushes.Note(new Crush(Server, 2_478, 1, _now.AddDays(-1), 1, ImmutableSortedDictionary<int, int>.Empty, 140, 160, ImmutableSortedDictionary<int, int>.Empty, 0, 0));
        crushes.Note(new Crush(Server, 2_478, 1, _now, 1, ImmutableSortedDictionary<int, int>.Empty, null, null, ImmutableSortedDictionary<int, int>.Empty, 0, 0));

        var bytes = ShareFile.Of(book, crushes, _now).Write();
        using var json = JsonDocument.Parse(bytes);

        Assert.Equal(["format", "prices", "crushes"], json.RootElement.EnumerateObject().Select(member => member.Name));
        Assert.All(json.RootElement.GetProperty("prices").EnumerateArray(), entry => Assert.Equal(["server", "item", "lot", "price", "date"], entry.EnumerateObject().Select(member => member.Name)));
        Assert.All(json.RootElement.GetProperty("crushes").EnumerateArray(), entry => Assert.Equal(["server", "item", "percent", "date"], entry.EnumerateObject().Select(member => member.Name)));

        var read = ShareFile.Read(bytes, _now)!;
        var hour = new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

        // To the hour; neither what is too old, nor of an unknown server, nor what someone else gave.
        Assert.Equal([new PriceEntry(Server, Item, 1, 90, hour), new PriceEntry(Server, Item, 10, 850, hour)], read.Prices);
        Assert.Equal([new CrushEntry(Server, 2_478, 150, hour.AddDays(-1))], read.Crushes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"format\":2,\"prices\":[],\"crushes\":[]}")]
    [InlineData("{\"format\":1,\"prices\":[{\"server\":\"x\"}],\"crushes\":[]}")]
    public void WhatIsNoSuchFileIsRefused(string text)
    {
        Assert.Null(ShareFile.Read(Encoding.UTF8.GetBytes(text), _now));
    }

    [Fact]
    public void WhatIsNoPriceIsLeftOut()
    {
        var file = new ShareFile(
            ShareFile.FormatVersion,
            [At(90), At(0), At(-5), At(long.MaxValue), At(90, 7), At(90, server: 0), At(90) with { Item = -1 }, At(90) with { Date = _now.AddDays(2) }, At(90) with { Date = _now.AddDays(-PriceBook.MarketDays) }, At(90) with { Date = DateTimeOffset.MinValue }],
            [new CrushEntry(Server, Item, -1, _now), new CrushEntry(Server, Item, 1e9, _now), new CrushEntry(Server, Item, 80, _now)]);
        var read = ShareFile.Read(file.Write(), _now)!;

        Assert.Equal(At(90), Assert.Single(read.Prices));
        Assert.Equal(80, Assert.Single(read.Crushes).Percent);
        Assert.Empty(ShareFile.Read("{\"format\":1}"u8, _now)!.Prices);
    }

    [Fact]
    public void SeveralAgreeOnTheMiddlePriceAndOneFarFromThemIsLeftOut()
    {
        var book = Book();

        book.Shared.Put("a", Saying(At(80), At(700, 10)));
        Assert.Equal((70, 1), (book.Prices[Item], book.Others[Item].Sources));

        // Two: the lower; four: those of three times the middle one go, whatever the average lets through.
        book.Shared.Put("b", Saying(At(90)));
        Assert.Equal((70, 2), (book.Prices[Item], book.Others[Item].Sources));
        book.Shared.Put("c", Saying(At(80)));
        book.Shared.Put("d", Saying(At(900)));
        Assert.Equal((80, 3), (book.Prices[Item], book.Others[Item].Sources));

        // Far from the average the game says: not believed, however many say it.
        foreach (var source in new[] { "a", "b", "c", "d" })
            book.Shared.Put(source, Saying(At(5_000)));

        Assert.Equal(100, book.Prices[Item]);
        Assert.Empty(book.Others);

        book.Shared.Put("a", Saying(At(80, server: Server + 1)));
        Assert.Equal(100, book.Prices[Item]);
    }

    [Fact]
    public void WithoutAnAverageOneSourceIsNotEnoughAndTwoThatContradictEachOtherSayNothing()
    {
        var book = Book(0);

        book.Shared.Put("a", Saying(At(80)));
        Assert.Empty(book.Prices);
        book.Shared.Put("b", Saying(At(900)));
        Assert.Empty(book.Prices);
        book.Shared.Put("B", Saying(At(90)));
        Assert.Equal(80, book.Prices[Item]);
        Assert.Equal(2, book.Shared.Sources.Count);
        book.Shared.Remove("a");
        Assert.Empty(book.Prices);
    }

    [Fact]
    public void WhatThePlayerReadHimselfStandsBeforeWhatOthersSay()
    {
        var book = Book();

        book.Shared.Put("a", Saying(At(80)));
        book.RememberMarket(new Dictionary<int, MarketPrice> { [Item] = new(_now.AddDays(-1), [95, 0, 0, 0]) }, Server);

        Assert.Equal(95, book.Prices[Item]);
        Assert.Empty(book.Others);
        Assert.NotNull(book.MarketOf(Item));
        Assert.Equal(100, book.Averages[Item]);
    }

    [Fact]
    public void EachServerHasItsPricesAndTheLastEnteredShows()
    {
        var book = Book();

        book.RememberMarket(new Dictionary<int, MarketPrice> { [Item] = new(_now, [95, 0, 0, 0]) }, Server);
        book.Learn(DateOnly.FromDateTime(_now.UtcDateTime), new Dictionary<int, long> { [Item] = 40 }.ToFrozenDictionary(), Server + 1);

        Assert.Equal((Server + 1, 40), (book.Server, book.Prices[Item]));
        Assert.Null(book.ReadAt(Item));

        book.Learn(DateOnly.FromDateTime(_now.UtcDateTime), new Dictionary<int, long> { [Item] = 110 }.ToFrozenDictionary(), Server);
        Assert.Equal((95, 110), (book.Prices[Item], book.Averages[Item]));
    }

    [Fact]
    public void ACoefficientIsTheOneSourcesAgreeOn()
    {
        var shared = new SharedBook();

        ShareFile Crushed(double percent)
        {
            return new ShareFile(ShareFile.FormatVersion, [], [new CrushEntry(Server, Item, percent, _now)]);
        }

        Assert.Null(shared.CrushOf(Server, Item));
        shared.Put("a", Crushed(120));
        shared.Put("b", Crushed(130));
        shared.Put("c", Crushed(4_000));

        Assert.Equal((120, 2), (shared.CrushOf(Server, Item)!.Value.Percent, shared.CrushOf(Server, Item)!.Value.Sources));
        Assert.Null(shared.CrushOf(Server + 1, Item));
    }
}
