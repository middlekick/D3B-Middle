using D3B.App.Localization;
using D3B.App.ViewModels.Targets;
using D3B.Bot.Tests.Runtime;
using D3B.Studio.Targets;

namespace D3B.App.Tests.ViewModels.Targets;

/// <summary>A text read as results, one a line (D829).</summary>
public sealed class SetReaderTests : IAsyncDisposable
{
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    [Fact]
    public void ALineIsAnItemWithOrWithoutItsNumberAProfessionALevelOrASum()
    {
        var reader = new SetReader(_play.Tables, id => id == TestPlay.Ash ? "Bois de Frêne" : id == TestPlay.Chestnut ? "Potion 2" : $"#{id}", (_, id) => id == TestPlay.Lumberjack ? "Bûcheron" : $"#{id}", Localizer.French);
        var (steps, unknown) = reader.Read("- 10 x bois de frene\r\nBois de Frêne x5\n\nPotion 2\nbucheron 60\nNiveau 120\n1 000 000 kamas\nBûcheron 300\nÉpée perdue\n99999999999 x Potion 2");

        Assert.Equal(
            [(TargetKind.Item, TestPlay.Ash, 15), (TargetKind.Item, TestPlay.Chestnut, 1), (TargetKind.Job, TestPlay.Lumberjack, 60), (TargetKind.Level, 0, 120), (TargetKind.Kamas, 0, 1_000_000)],
            steps.Select(step => (step.Kind, step.ThingId, step.Amount)));

        // A level nobody has, a name unknown and a number too large are told, never guessed.
        Assert.Equal(["Bûcheron 300", "Épée perdue", "99999999999 x Potion 2"], unknown);
        Assert.Empty(reader.Read("").Steps);
    }
}
