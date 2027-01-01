using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Tests.Runtime;
using D3B.Engine.Tactics;
using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Tests.Fights;

/// <summary>What a character sets of its fights, over the host's own (D805).</summary>
public sealed class FightChoiceTests
{
    private static readonly CharacterKey _key = new(7, 42);

    private static IConfiguration Of(IEnumerable<KeyValuePair<string, string?>> values)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void WhatACharacterDoesNotSetFollowsTheHostsAndWhatItSetsReplacesIt()
    {
        var general = new FightConduct { AllowsSpectators = true, Placement = PlacementRule.NearestEnemies, ExcludedSpells = [5] };

        Assert.Equal(general, FightChoice.Inherited.Over(general));
        Assert.Equal(general with { AllowsSpectators = false, ExcludedSpells = [] }, new FightChoice { AllowsSpectators = false, ExcludedSpells = [] }.Over(general));
    }

    [Fact]
    public void AChoiceReadsBackFromTheConfigurationItWritesAnEmptiedListIncluded()
    {
        var choice = new FightChoice { AllowsSpectators = false, Placement = PlacementRule.Judged, ExcludedSpells = [] };
        var read = Assert.Single(FightChoice.Read(Of(choice.ToConfiguration(_key).Where(pair => pair.Value is not null))));

        Assert.Equal(_key, read.Key);
        Assert.Equal((false, null, PlacementRule.Judged), (read.Value.AllowsSpectators, read.Value.ReadiesAtOnce, read.Value.Placement));
        Assert.Empty(read.Value.ExcludedSpells!);
        Assert.Equal([5, 9], FightChoice.Read(Of(new FightChoice { ExcludedSpells = [9, 5] }.ToConfiguration(_key)))[_key].ExcludedSpells!);
        Assert.All(FightChoice.Inherited.ToConfiguration(_key).Values, Assert.Null);
        Assert.Empty(FightChoice.Read(Of([])));
    }

    [Theory]
    [InlineData("Fights:Of:7:x:Placement", "Judged")]
    [InlineData("Fights:Of:7:42:Placement", "Closest")]
    [InlineData("Fights:Of:7:42:AllowsSpectators", "maybe")]
    public void AValueThatDoesNotReadStopsTheHost(string key, string value)
    {
        Assert.Throws<InvalidOperationException>(() => FightChoice.Read(Of([new(key, value)])));
    }

    [Fact]
    public async Task ACharactersBotReadsItsOwnChoiceAndTheOthersTheHosts()
    {
        await using var play = new TestPlay();
        var (_, bot) = await play.EnterAsync(300);

        play.Bots.Conduct = new FightConduct { Placement = PlacementRule.NearestEnemies };
        play.Bots.Choose(new CharacterKey(1, 1), new FightChoice { ReadiesAtOnce = true });
        Assert.Equal(play.Bots.Conduct, bot.ConductOf());

        play.Bots.Choose(bot.Key, new FightChoice { Placement = PlacementRule.FurthestFromEnemies });
        Assert.Equal(play.Bots.Conduct with { Placement = PlacementRule.FurthestFromEnemies }, bot.ConductOf());
    }
}
