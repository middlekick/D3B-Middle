using CsCheck;
using D3B.Engine.World;

namespace D3B.Engine.Tests.World;

public sealed class LoopOrderTests
{
    [Fact]
    public void ALoopThatCrossesItselfIsUncrossed()
    {
        // The corners of a square, ten apart, given crosswise.
        (int X, int Y)[] corners = [(0, 0), (10, 10), (10, 0), (0, 10)];

        int Between(int from, int to)
        {
            return Math.Abs(corners[from].X - corners[to].X) + Math.Abs(corners[from].Y - corners[to].Y);
        }

        var order = LoopOrder.Of(4, Between);

        Assert.Equal(60, LoopOrder.LengthOf([0, 1, 2, 3], Between));
        Assert.Equal(40, LoopOrder.LengthOf(order, Between));
        Assert.Equal(0, order[0]);
    }

    [Fact]
    public void AnOrderIsNeverLongerThanTheOneGivenAndHoldsEveryStopOnce()
    {
        // The distances of one way and the other differ, as those of one-way doors do.
        Gen.Int[0, 50].Array[81].Select(Gen.Bool).Sample((distances, closes) =>
        {
            int Between(int from, int to)
            {
                return distances[(from * 9) + to];
            }

            var order = LoopOrder.Of(9, Between, closes);

            return order.Order().SequenceEqual(Enumerable.Range(0, 9))
                && order[0] == 0
                && (closes || order[^1] == 8)
                && LoopOrder.LengthOf(order, Between, closes) <= LoopOrder.LengthOf([.. Enumerable.Range(0, 9)], Between, closes);
        });
    }
}
