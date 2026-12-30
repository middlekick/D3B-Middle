using D3B.App.ViewModels.World;
using D3B.Bot.Harvesting;
using D3B.Storage.Runs;

namespace D3B.App.Tests.ViewModels.World;

public sealed class WorldCircuitViewModelTests
{
    private const int Ash = 303;
    private const int Forest = 10;
    private const int Grove = 20;

    private static HarvestCircuit Loop(int subArea, double perHour)
    {
        return new HarvestCircuit([1], TimeSpan.FromMinutes(5), 1, 0, new Dictionary<int, double> { [Ash] = perHour }) { SubAreas = [subArea] };
    }

    private static RunRecord Run(int subArea, int item, long count)
    {
        return new RunRecord { SubAreaId = subArea, StartedAt = DateTimeOffset.UnixEpoch, LastAt = DateTimeOffset.UnixEpoch.AddHours(1), Items = { [item] = count } };
    }

    [Fact]
    public void ARunCorrectsTheReckoningByWhatItsOwnWayOfGoingAboutShouldHaveBrought()
    {
        var former = Loop(Forest, 1000);
        var best = Loop(Grove, 2000);

        // 500 of the 1,000 reckoned, then 1,000 of the 2,000: half, both times, with a quarter of an hour given to the reckoning.
        var before = WorldCircuitViewModel.Played([Run(Forest, Ash, 500)], [Ash], former, best);
        var since = WorldCircuitViewModel.Played([Run(Grove, Ash, 1000)], [Ash], former, best);

        Assert.Equal(0.6, before.Share, 6);
        Assert.Equal(before, since);
        Assert.Equal(TimeSpan.FromHours(1), before.Played);
    }

    [Fact]
    public void ARunThatGatheredMostlyOtherThingsSaysNothing()
    {
        var mixed = Run(Forest, Ash, 10);

        mixed.Items[999] = 500;

        Assert.Equal((1, TimeSpan.Zero), WorldCircuitViewModel.Played([mixed, Run(Forest, 999, 50)], [Ash], Loop(Forest, 1000), null));
    }
}
