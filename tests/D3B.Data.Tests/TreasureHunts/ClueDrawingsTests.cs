using D3B.Data.TreasureHunts;

namespace D3B.Data.Tests.TreasureHunts;

public sealed class ClueDrawingsTests
{
    private const int Candle = 868;
    private const int CandleGraphic = 69_462;
    private const int UnknownClue = 852;

    [Fact]
    public void EveryKnownClueHasItsOwnGraphicsAlone()
    {
        var graphics = ClueDrawings.Known.SelectMany(clue => ClueDrawings.Of(clue).ToArray()).ToList();

        Assert.All(ClueDrawings.Known, clue => Assert.False(ClueDrawings.Of(clue).IsEmpty));
        Assert.Equal(graphics.Count, graphics.Distinct().Count());
        Assert.True(ClueDrawings.Of(UnknownClue).IsEmpty);
    }

    [Fact]
    public void AClueIsOnTheMapsDrawnWithItAndOneOfNoKnownGraphicOnNone()
    {
        var drawings = MapDrawings.Of(new Dictionary<long, int[]> { [7] = [CandleGraphic, 5], [3] = [5, 6], [9] = [CandleGraphic] });

        // Drawn on one map alone, a graphic tells no map from another, and is not kept.
        Assert.Equal([5], drawings.OfMap(3).ToArray());
        Assert.Equal([5, CandleGraphic], drawings.OfMap(7).ToArray());
        Assert.True(drawings.OfMap(8).IsEmpty);

        Assert.True(ClueDrawings.IsOn(drawings, 7, Candle));
        Assert.True(ClueDrawings.IsOn(drawings, 9, Candle));
        Assert.False(ClueDrawings.IsOn(drawings, 3, Candle));
        Assert.False(ClueDrawings.IsOn(drawings, 7, UnknownClue));
    }

    [Theory]
    [InlineData(new[] { 1, 1 }, new[] { 5, 6 })]
    [InlineData(new[] { 2, 1 }, new[] { 5 })]
    public void DrawingsWhoseEndsDoNotCoverTheGraphicsAreRefused(int[] ends, int[] graphics)
    {
        Assert.Throws<ArgumentException>(() => new MapDrawings(new long[] { 1, 2 }, ends, graphics));
    }
}
