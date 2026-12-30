using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Quests;

/// <summary>What the quests' texts name (D677): the page here is invented.</summary>
public sealed class QuestReaderTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    [Fact]
    public void AGuidesSentenceKeepsWhereItIsAndWhomAndWhatItNames()
    {
        var steps = new QuestReader(_play.Tables, _play.Texts).StepsOf("Allez en [4,-18] pour voir Pépé Ronchon. Choisissez « Demander son chemin ».\nPartez en [5,-18!] et [4,-19]. Tuez les larves du coin.");

        Assert.Equal([(4, -18), (4, -18), (5, -18), (4, -19), (4, -19)], steps.Select(step => step.At));
        Assert.Equal([TestPlay.WayNpcId], steps[0].Npcs);
        Assert.Equal(["demander son chemin"], steps[1].Replies);
        Assert.Equal([TestPlay.LarvaId], steps[^1].Monsters);
        Assert.Equal([false, false, false, false, true], steps.Select(step => step.IsFight));
    }

    [Fact]
    public void AnObjectiveIsGivenTheSentenceThatSpeaksOfIt()
    {
        var reader = new QuestReader(_play.Tables, _play.Texts);
        var page = new GuidePage(new Uri("https://example.com"), [], []) { Steps = reader.StepsOf("Passez par la fontaine en [5,-18]. Il faut une dizaine de larves en [4,-19]. Retournez voir Pépé Ronchon en [4,-18].") };

        Assert.True(_play.Tables.Quests.TryGetQuest(TestPlay.WordsQuestId, out var quest));

        var hunt = reader.LeadOf(quest, TestPlay.WordsObjectiveId, page, _ => null);
        var meet = reader.LeadOf(quest, TestPlay.MeetObjectiveId, page, _ => null);

        Assert.True(hunt.IsFight);
        Assert.Equal([TestPlay.LarvaId], hunt.Prey);
        Assert.Equal([(4, -19)], hunt.Places);
        Assert.Equal([(4, -18)], meet.Places);
        Assert.Equal([TestPlay.WayNpcId], meet.Npcs);
        Assert.Equal([(4, -19), (5, -18)], meet.Others.Order());
    }
}
