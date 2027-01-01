using D3B.Bot.Crafting;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Crafting;

/// <summary>What is noted of a craft, whoever makes it, and what it teaches (D786).</summary>
public sealed class CraftLearnerTests : IAsyncDisposable
{
    private const int Bread = 468;
    private const int Farmer = 28;

    private readonly CraftBook _book = new();
    private readonly TestPlay _play;

    public CraftLearnerTests()
    {
        _play = new TestPlay([new CraftLearner(_book, new FakeTimeProvider())]);
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static JobExperiencesEvent Job(int level, long experience)
    {
        return new JobExperiencesEvent { Jobs = { new JobExperience { JobId = Farmer, Level = level, Experience = experience } } };
    }

    [Fact]
    public async Task ACraftIsNotedWithItsCountAndWhatTheProfessionLearned()
    {
        var (connection, _) = await _play.EnterAsync(301, TestPlay.MapId, TestPlay.Account with { ServerId = 401 });

        // As measured: a harvest teaches too, and is no craft.
        connection.Server(Job(58, 33_157));
        connection.Server(Job(58, 33_167));
        connection.Server(new CraftStartedEvent { SkillId = 27 });
        connection.Client(new CraftRecipeRequest { ItemId = Bread });
        connection.Server(new CraftCountEvent { Count = 487 });
        connection.Server(new CraftResultEvent { Result = CraftResult.Success });
        connection.Server(Job(58, 33_654));
        connection.Server(new CraftCountEvent { Count = 1 });

        // One that taught nothing, then one that failed.
        connection.Server(new CraftResultEvent { Result = CraftResult.Success });
        connection.Server(new CraftCountEvent { Count = 1 });
        connection.Server(new CraftResultEvent { Result = CraftResult.Failed });
        connection.Server(new CraftCountEvent { Count = 1 });

        Assert.Equal([(Bread, 487, Farmer, 58, 487L), (Bread, 1, 0, 0, 0L)], _book.All.Select(craft => (craft.ItemId, craft.Count, craft.JobId, craft.JobLevel, craft.Experience)));
        Assert.Equal((TestPlay.Key, 401), (_book.All[0].Character, _book.All[0].ServerId));
    }

    [Fact]
    public void WhatAWorkTeachesIsWhatTheCapturesShow()
    {
        Assert.Equal([10, 14, 18, 22], Enumerable.Range(0, 4).Select(tier => JobLearning.OfHarvest(Math.Max(1, 20 * tier))));
        Assert.Equal((720, 3_060, 33_060, 34_220, 398_000), (JobLearning.FloorOf(9), JobLearning.FloorOf(18), JobLearning.FloorOf(58), JobLearning.FloorOf(59), JobLearning.FloorOf(200)));

        // An item of level 1 made at level 9 gave 10.
        Assert.Equal(10, (int)JobLearning.OfCraft(1, 9));
        Assert.Equal(0, JobLearning.OfCraft(1, 102));
        Assert.Equal(2_000, JobLearning.OfCraft(100, 100));
    }

    [Fact]
    public void TheShareAnItemGaveIsThatOfItsLastCraft()
    {
        Assert.Null(_book.ShareOf(Bread, 1));
        _book.Note(new CraftMade(default, 401, Bread, 629, Farmer, 58, 629, default));
        _book.Note(new CraftMade(default, 401, Bread, 1, 0, 0, 0, default));

        // One each, where the rule says two.
        Assert.Equal(1, _book.ShareOf(Bread, 1)!.Value * JobLearning.OfCraft(1, 58), 6);
        Assert.Null(_book.ShareOf(2, 1));
    }
}
