using System.Net;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Quests;

/// <summary>The guide's site as a test wants it: an index of one page, and that page.</summary>
internal sealed class StubGuide : HttpMessageHandler
{
    public const string Page = "leacutepeacutee-oublieacutee.html";

    private readonly string _html;

    /// <summary>Gets what was asked, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>Gets or sets whether the site answers.</summary>
    public bool IsUp { get; set; } = true;

    public StubGuide(string html)
    {
        _html = html;
    }

    public static QuestGuide GuideOf(TestPlay play, StubGuide site, string directory)
    {
        return new QuestGuide(new HttpClient(site), play.Tables, play.Texts, play.Time, directory);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsolutePath.TrimStart('/');

        Asked.Add(address);

        return Task.FromResult(!IsUp ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(address is Page ? _html : $"<urlset><url><loc>https://www.dofuspourlesnoobs.com/{Page}</loc></url><url><loc>https://www.dofuspourlesnoobs.com/blog/une-page</loc></url></urlset>"),
        });
    }
}
