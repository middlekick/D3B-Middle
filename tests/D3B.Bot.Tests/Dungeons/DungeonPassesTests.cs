using D3B.Bot.Characters;
using D3B.Bot.Dungeons;

namespace D3B.Bot.Tests.Dungeons;

/// <summary>What the tries at the dungeons say (D774, D775).</summary>
public sealed class DungeonPassesTests
{
    private static readonly CharacterKey _character = new(1, 2);
    private static readonly DateTimeOffset _start = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static DungeonPass Pass(int minutes, DungeonPassEnd end, int detours = 0, bool isWhole = true)
    {
        return new DungeonPass(Guid.NewGuid(), _character, 1, 7, _start) { LastAt = _start.AddMinutes(minutes), End = end, Detours = detours, IsWhole = isWhole, Rooms = 5 };
    }

    [Fact]
    public void TheWayThroughADungeonIsWhatTheLastTrySaysOfIt()
    {
        Assert.Equal(DungeonRoute.Unknown, DungeonPasses.RouteOf([]));

        // A fight lost, a try cut, and one taken up midway say nothing of the way.
        Assert.Equal(DungeonRoute.Unknown, DungeonPasses.RouteOf([Pass(1, DungeonPassEnd.Lost), Pass(2, DungeonPassEnd.Open)]));
        Assert.Equal(DungeonRoute.Unknown, DungeonPasses.RouteOf([Pass(1, DungeonPassEnd.Done, isWhole: false)]));
        Assert.Equal(DungeonRoute.Simple, DungeonPasses.RouteOf([Pass(1, DungeonPassEnd.Rooms), Pass(2, DungeonPassEnd.Done), Pass(3, DungeonPassEnd.Lost)]));
        Assert.Equal(DungeonRoute.Detour, DungeonPasses.RouteOf([Pass(1, DungeonPassEnd.Done), Pass(2, DungeonPassEnd.Done, detours: 1)]));
        Assert.Equal(DungeonRoute.Stuck, DungeonPasses.RouteOf([Pass(1, DungeonPassEnd.Done), Pass(2, DungeonPassEnd.Door)]));
    }

    [Fact]
    public void ATryStoppedNotLongAgoIsGoneOnWithAndNoOther()
    {
        var passes = new DungeonPasses();
        var stopped = Pass(10, DungeonPassEnd.Open);

        passes.Remember(Pass(5, DungeonPassEnd.Done));
        passes.Remember(stopped);

        Assert.Equal(stopped, passes.LeftOpen(_character, 7, _start.AddMinutes(20)));
        Assert.Null(passes.LeftOpen(_character, 8, _start.AddMinutes(20)));
        Assert.Null(passes.LeftOpen(new(1, 3), 7, _start.AddMinutes(20)));
        Assert.Null(passes.LeftOpen(_character, 7, _start.AddMinutes(10) + DungeonPasses.Resumed + TimeSpan.FromMinutes(1)));

        passes.Note(stopped with { End = DungeonPassEnd.Lost, Won = 4 });
        Assert.Null(passes.LeftOpen(_character, 7, _start.AddMinutes(20)));
        Assert.Equal(2, passes.All.Count);
        Assert.True(passes.All[stopped.Id].IsLostToBoss);
    }
}
