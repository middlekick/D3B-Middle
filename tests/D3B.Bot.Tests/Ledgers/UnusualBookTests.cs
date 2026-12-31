using D3B.Bot.Ledgers;
using D3B.Bot.Tests.Runtime;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Ledgers;

/// <summary>What waits for the owner's answer, and how long and far an answer goes (D757).</summary>
public sealed class UnusualBookTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 31, 20, 0, 0, TimeSpan.Zero));

    private static UnusualOperation Of(bool isSale, long price, int quantity = 10)
    {
        return new UnusualOperation(isSale, 291, TestPlay.Key, TestPlay.Ash, quantity, price, 1_000, default);
    }

    [Theory]
    [InlineData(true, 91, true)]
    [InlineData(true, 89, false)]
    [InlineData(true, 500, true)]
    [InlineData(false, 109, true)]
    [InlineData(false, 111, false)]
    [InlineData(false, 5, true)]
    public void AnAgreementHoldsForAPriceHardlyWorse(bool isSale, long price, bool expected)
    {
        var book = new UnusualBook(_time);

        Assert.False(book.Confirms(Of(isSale, 100)));
        book.Answer(Of(isSale, 100), true);
        Assert.Equal(expected, book.Confirms(Of(isSale, price)));
        Assert.Equal(expected ? 0 : 1, book.Pending.Length);
    }

    [Fact]
    public void ARefusalIsNotAskedAgainForADayAndTheSameLotIsAskedOnce()
    {
        var book = new UnusualBook(_time);

        book.Confirms(Of(true, 100));
        book.Confirms(Of(true, 90));
        book.Confirms(Of(true, 90, 100));

        Assert.Equal([90, 90], book.Pending.Select(operation => operation.Price));
        book.Answer(book.Pending[0], false);
        Assert.False(book.Confirms(Of(true, 100)));
        Assert.Equal(100, Assert.Single(book.Pending).Quantity);

        _time.Advance(UnusualBook.Life);
        Assert.False(book.Confirms(Of(true, 100)));
        Assert.Equal(2, book.Pending.Length);
    }
}
