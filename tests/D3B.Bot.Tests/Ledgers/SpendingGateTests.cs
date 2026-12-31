using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Ledgers;

public sealed class SpendingGateTests
{
    private static readonly CharacterKey _first = new(1, 10);
    private static readonly CharacterKey _second = new(1, 20);

    [Fact]
    public void NothingMayBeSpentUntilTheOwnerSaysHowMuch()
    {
        var gate = SpendingGate.Read(new ConfigurationBuilder().Build(), new FakeTimeProvider());

        Assert.Equal(0, gate.LeftFor(_first, 0));
        gate.PerSession = 100;
        Assert.Equal(0, gate.LeftFor(_first, 0));
        gate.PerDay = 200;
        Assert.Equal(100, gate.LeftFor(_first, 0));
    }

    [Fact]
    public void TheDayTheCharacterAndTheSessionEachHaveTheirLimit()
    {
        var time = new FakeTimeProvider();
        var gate = new SpendingGate(time) { PerDay = 200, PerCharacter = 150, PerSession = 100 };

        gate.Spend(_first, 90);
        Assert.Equal(10, gate.LeftFor(_first, 90));
        Assert.Equal(60, gate.LeftFor(_first, 0));
        Assert.Equal(100, gate.LeftFor(_second, 0));

        gate.Spend(_second, 100);
        Assert.Equal(10, gate.LeftFor(_first, 0));

        gate.IsCut = true;
        Assert.Equal(0, gate.LeftFor(_first, 0));
        gate.IsCut = false;

        time.Advance(TimeSpan.FromDays(1));
        Assert.Equal(100, gate.LeftFor(_first, 0));
    }

    [Fact]
    public void TheLimitsReadBackFromWhatTheyAreKeptAs()
    {
        var gate = new SpendingGate(new FakeTimeProvider()) { IsCut = true, PerDay = 200_000, PerSession = 100_000 };
        var read = SpendingGate.Read(new ConfigurationBuilder().AddInMemoryCollection(gate.ToConfiguration()).Build(), new FakeTimeProvider());

        Assert.Equal((true, 200_000, 0, 100_000), (read.IsCut, read.PerDay, read.PerCharacter, read.PerSession));
        Assert.Throws<InvalidOperationException>(() => SpendingGate.Read(new ConfigurationBuilder().AddInMemoryCollection([new(SpendingGate.PerDayKey, "-1")]).Build(), new FakeTimeProvider()));
    }
}
