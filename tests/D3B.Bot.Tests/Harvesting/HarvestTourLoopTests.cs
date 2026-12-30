using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;

namespace D3B.Bot.Tests.Harvesting;

public sealed class HarvestTourLoopTests
{
    private readonly HarvestTour _tour = new(new HarvestSightings(), new GraphicSkills());

    [Fact]
    public void TheLoopIsJoinedAtItsNearestMapThenGoesOnInItsOrderAndComesRound()
    {
        long[] loop = [1, 2, 3, 4];

        // Out of it, every map of it left is a way in; a map of the zone out of the loop waits.
        Assert.Equal([1L, 2L, 3L, 4L], _tour.Follow(loop, 99, [1, 2, 3, 4, 7]).Order());

        Assert.Equal([4L], _tour.Follow(loop, 3, [1, 2, 4, 7]));
        Assert.Equal([1L], _tour.Follow(loop, 4, [1, 2, 7]));

        // Gone to the bank, it goes on from the last map of the loop.
        Assert.Equal([1L], _tour.Follow(loop, 99, [1, 2, 7]));

        // A map growing back is passed over, and the maps out of the loop come once it has none left.
        Assert.Equal([2L], _tour.Follow(loop, 99, [2, 7]));
        Assert.Equal([7L], _tour.Follow(loop, 2, [7]));
    }

    [Fact]
    public void AZoneWithoutALoopLeavesTheNearestMapToChoose()
    {
        Assert.Equal([1L, 2L], _tour.Follow([], 1, [1, 2]).Order());
    }
}
