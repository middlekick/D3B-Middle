using D3B.Bot.Tests.Runtime;
using D3B.Data.Quests;
using D3B.Data.Tests;

namespace D3B.Bot.Tests.Quests;

/// <summary>The guide's reader (D663): a quest's page found by its name, its positions and names kept, and the site asked sparingly.</summary>
public sealed class QuestGuideTests : IAsyncDisposable
{
    private const string Html = """
        <html><head><title>[1,1]</title></head><body><script>var a = "[2,2]";</script>
        <strong>Position de lancement :</strong> Astrub&nbsp;[4,-18].<br />
        <strong>&Agrave; pr&eacute;voir&nbsp;:</strong><ul><li>5 x Cendre.</li><li>Du courage</li></ul>
        <p>Parlez &agrave; <b>P&eacute;p&eacute;</b> Ronchon en [ 5 ; -18 ], puis allez au nord. Un garde vous attend en [4,-19] : c&#39;est P&eacute;p&eacute; Ronchonneau.</p>
        </body></html>
        """;

    private readonly TestPlay _play = new();
    private readonly TemporaryDirectory _directory = new();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private Quest Quest(int id)
    {
        Assert.True(_play.Tables.Quests.TryGetQuest(id, out var quest));

        return quest;
    }

    [Fact]
    public async Task APageGivesItsPositionsInOrderWithWhomItNamesThereAndWhatToBring()
    {
        using var guide = StubGuide.GuideOf(_play, new StubGuide(Html), _directory.Combine("guide"));

        var found = guide.FindAsync(Quest(TestPlay.GuidedQuestId), TestContext.Current.CancellationToken);

        _play.Time.Advance(TimeSpan.FromSeconds(6));

        var page = await found;

        Assert.NotNull(page);
        Assert.Equal($"https://www.dofuspourlesnoobs.com/{StubGuide.Page}", page.Link.AbsoluteUri);
        Assert.Equal([(4, -18), (5, -18), (4, -19)], page.Stops.Select(stop => (stop.X, stop.Y)));
        Assert.Equal([0, 1, 0], page.Stops.Select(stop => stop.Npcs.Count));
        Assert.Equal([TestPlay.WayNpcId], page.Stops[1].Npcs);
        Assert.Equal([(TestPlay.Ash, 5)], page.ToBring);
    }

    [Fact]
    public async Task TheSiteIsAskedOncePerPageAndNotAtAllForAQuestItsIndexLacks()
    {
        var site = new StubGuide(Html);

        using (var guide = StubGuide.GuideOf(_play, site, _directory.Combine("guide")))
        {
            Assert.Null(await guide.FindAsync(Quest(TestPlay.BossQuestId), TestContext.Current.CancellationToken));

            var found = guide.FindAsync(Quest(TestPlay.GuidedQuestId), TestContext.Current.CancellationToken);

            // Seconds go by between two requests.
            Assert.False(found.IsCompleted);
            Assert.Equal(["sitemap.xml"], site.Asked);
            _play.Time.Advance(TimeSpan.FromSeconds(6));
            Assert.NotNull(await found);
            Assert.NotNull(await guide.FindAsync(Quest(TestPlay.GuidedQuestId), TestContext.Current.CancellationToken));
        }

        // Kept on the disk from one run to the next.
        using var next = StubGuide.GuideOf(_play, site, _directory.Combine("guide"));

        Assert.NotNull(await next.FindAsync(Quest(TestPlay.GuidedQuestId), TestContext.Current.CancellationToken));
        Assert.Equal(["sitemap.xml", StubGuide.Page], site.Asked);
    }

    [Fact]
    public async Task ASiteThatDoesNotAnswerSaysNothingOfTheQuestAndIsAskedAgain()
    {
        var site = new StubGuide(Html) { IsUp = false };

        using var guide = StubGuide.GuideOf(_play, site, _directory.Combine("guide"));

        Assert.Null(await guide.FindAsync(Quest(TestPlay.GuidedQuestId), TestContext.Current.CancellationToken));

        site.IsUp = true;

        var found = guide.FindAsync(Quest(TestPlay.GuidedQuestId), TestContext.Current.CancellationToken);

        while (!found.IsCompleted)
        {
            _play.Time.Advance(TimeSpan.FromSeconds(6));
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        Assert.NotNull(await found);
    }
}
