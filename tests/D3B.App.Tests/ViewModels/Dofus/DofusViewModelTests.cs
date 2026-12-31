using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests.ViewModels.Dofus;

/// <summary>The Dofus' tab (D716): how far the character is, what a Dofus takes, and the run that goes on from there.</summary>
public sealed class DofusViewModelTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();
    private readonly Localizer _localizer = new(Localizer.English);
    private IHost? _host;

    // The glyphs of the test's pack are drawn, which needs the platform.
    private static Task<bool> OnTheUIThreadAsync(Func<Task> body)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(DofusViewModelTests).Assembly).Dispatch(
            async () =>
            {
                await body();

                return true;
            },
            TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _host?.Dispose();
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private async Task<(MainViewModel Main, TestConnection Connection, BotActor Bot)> OpenedAsync(params int[] finished)
    {
        _host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);

        var (connection, bot) = await _play.EnterAsync(301);
        var main = new MainViewModel(await TestHosts.RunningAsync(_host), _localizer);

        connection.Server(new QuestListEvent { Finished = { finished.Select(quest => new FinishedQuest { QuestId = quest, Times = 1 }) } });
        await bot.ProcessedAsync();
        main.Refresh();
        main.ShowDofus();

        return (main, connection, bot);
    }

    [Fact]
    public Task EachDofusSaysHowFarTheCharacterIsAndTheOneShownWhatItTakes()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, connection, bot) = await OpenedAsync(TestPlay.ZoneQuestId);
            var page = main.Dofus;

            // The one the game's data give no source is last, though its level is lower.
            Assert.Equal([TestPlay.DofusItemId, TestPlay.LostDofusItemId], page.Rows.Select(row => row.Source.ItemId));
            Assert.Equal("The game’s data do not say how it is obtained.", page.Rows[1].Origin);
            Assert.Equal("0 Dofus of 2", page.CountText);
            Assert.Equal(page.Steps.Count(step => step.IsDone) + " / " + page.Steps.Count, page.Rows[0].Standing);
            Assert.Equal([TestPlay.ZoneQuestId], page.Steps.Where(step => step.IsDone).SelectMany(step => step.Quests));
            Assert.Contains(page.Steps, step => step.AutomationText == "by hand");
            Assert.Equal("0 / 2", Assert.Single(page.Needs).Count);
            Assert.NotEmpty(page.Manual);
            Assert.True(page.HasWay);

            connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = 51, ItemId = TestPlay.DofusItemId, Quantity = 1 }, Position = InventoryItem.NotWorn } });
            await bot.ProcessedAsync();
            main.Refresh();

            Assert.Equal(("held", true), (page.Rows[0].Standing, page.Rows[0].IsDone));

            page.OnlyMissing = true;
            page.Rows[0].SelectCommand.Execute(null);

            Assert.Equal(TestPlay.LostDofusItemId, page.Selected!.Source.ItemId);
            Assert.False(page.HasWay);
            Assert.Empty(page.Steps);
        });
    }

    [Fact]
    public Task DoingEverythingRunsTheQuestsLeftAndSpendsNothingUnlessToldTo()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, _, bot) = await OpenedAsync(TestPlay.ZoneQuestId);
            var page = main.Dofus;

            Assert.False(page.AllowsPurchases);
            page.PlayCommand.Execute(null);

            Assert.Null(page.Character!.Error);

            var run = bot.Activity!;

            await TestWalks.AdvanceUntilAsync(_play.Time, () => run.Activity.Played is QuestActivity);
            Assert.False(page.PlayCommand.CanExecute(null));

            run.Stop();
            await run.Completion;

            page.AllowsPurchases = true;
            page.Budget = 5_000;
            page.MakeProfileCommand.Execute(null);

            var written = Assert.IsType<ProfileViewModel>(main.Profiles.Editing).Editor!.Write()!.Replace(" ", "", StringComparison.Ordinal);

            Assert.Contains("\"allowPurchases\":true", written, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"budget\":5000", written, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestPlay.ZoneQuestId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",", written, StringComparison.Ordinal);
        });
    }

    [Fact]
    public Task TheSummaryOpensBeforeAnythingStartsAndItsButtonStartsTheRun()
    {
        return OnTheUIThreadAsync(async () =>
        {
            var (main, _, bot) = await OpenedAsync(TestPlay.ZoneQuestId);
            var view = new DofusView { DataContext = main.Dofus };

            // A plain window: the studio's has no overlay for a menu under the headless platform.
            var window = new Window { Content = view, Width = 1200, Height = 820 };

            window.Show();
            Dispatcher.UIThread.RunJobs();

            var opener = view.GetVisualDescendants().OfType<Button>().Single(button => button.Flyout is Flyout && button.Classes.Contains("Primary"));

            opener.Flyout!.ShowAt(opener);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(bot.Activity);

            var start = window.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, main.Dofus.PlayCommand));

            Assert.True(start.IsEffectivelyVisible);
            start.Command!.Execute(null);
            Assert.NotNull(bot.Activity);

            bot.Activity.Stop();
            await bot.Activity.Completion;
            window.Close();
        });
    }

    [Fact]
    public Task TheTabIsDrawnInFrenchWithNoTextLeftOut()
    {
        return OnTheUIThreadAsync(async () =>
        {
            Localizer.Instance.Use(Localizer.French);
            _host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
            await _play.EnterAsync(301);

            var main = new MainViewModel(await TestHosts.RunningAsync(_host), Localizer.Instance);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowDofus();
            Dispatcher.UIThread.RunJobs();

            var view = window.GetVisualDescendants().OfType<DofusView>().Single(view => view.IsEffectivelyVisible);
            var texts = view.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).OfType<string>().Where(text => text.Length > 0).ToList();

            Localizer.Instance.Use(Localizer.English);
            window.Close();

            Assert.Contains("Tout faire…", texts);
            Assert.Contains("Quêtes, dans l’ordre", texts);
            Assert.All(texts, text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
        });
    }
}
