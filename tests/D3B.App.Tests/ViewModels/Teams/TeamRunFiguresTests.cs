using D3B.App.ViewModels.Teams;
using D3B.Storage.Runs;

namespace D3B.App.Tests.ViewModels.Teams;

public sealed class TeamRunFiguresTests
{
    private static readonly DateTimeOffset _start = new(2027, 1, 1, 20, 0, 0, TimeSpan.Zero);

    private static RunRecord Run(long character, long? leader, int from, int minutes, long kamas, int won = 0, int server = 1)
    {
        var ended = _start.AddMinutes(from + minutes);

        return new RunRecord { AccountId = character, CharacterId = character, CharacterName = $"C{character}", LeaderId = leader, ServerId = server, StartedAt = _start.AddMinutes(from), LastAt = ended, EndedAt = ended, Kamas = kamas, FightsWon = won, Items = new() { [5] = 10 }, Prices = new() { [5] = 100 } };
    }

    [Fact]
    public void ASessionIsItsLeadersWithWhatEachFollowerBroughtMeanwhileAndEachFightCountsOnce()
    {
        var row = Assert.Single(TeamRunFigures.Of([Run(1, 1, 0, 120, 1_000, won: 40), Run(2, 1, 0, 120, 500, won: 40), Run(9, null, 0, 120, 90_000)], null));

        Assert.Equal(["C1", "C2"], row.Members);
        Assert.Equal((1, TimeSpan.FromHours(2), 40, 1_500L, 2_000L), (row.Sessions, row.Time, row.Won, row.Received, row.Loot));
        Assert.Equal(750, row.PerHour(row.Received));
    }

    [Fact]
    public void AFollowersLongSessionIsSharedBetweenItsLeadersAndAShortVisitMakesNoComposition()
    {
        // The follower stays while its leader plays twice; another only passes by.
        var rows = TeamRunFigures.Of([Run(1, 1, 0, 60, 0), Run(1, 1, 60, 60, 0), Run(2, 1, 0, 120, 1_200), Run(3, 1, 0, 10, 300)], null);
        var row = Assert.Single(rows);

        Assert.Equal(["C1", "C2"], row.Members);
        Assert.Equal((2, 1_500L), (row.Sessions, row.Received));
    }

    [Fact]
    public void TheCompositionsAreComparedByTheHourAndThoseUnderAnHourComeLast()
    {
        var rows = TeamRunFigures.Of([Run(1, 1, 0, 120, 1_000), Run(2, 1, 0, 120, 0), Run(1, 1, 200, 60, 5_000), Run(3, 1, 200, 60, 0), Run(1, 1, 300, 20, 900_000), Run(4, 1, 300, 20, 0)], null);

        Assert.Equal(["C3", "C2", "C4"], rows.Select(row => row.Members[1]));
        Assert.Equal([true, true, false], rows.Select(row => row.IsMeasured));
    }

    [Fact]
    public void TheSameCharactersOnAnotherServerAreAnotherTeam()
    {
        Assert.Empty(TeamRunFigures.Of([Run(1, 1, 0, 60, 0), Run(2, 1, 0, 60, 0, server: 2)], null));
    }
}
