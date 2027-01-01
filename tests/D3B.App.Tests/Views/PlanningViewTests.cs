using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Planning;
using D3B.App.ViewModels.Studio;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Storage.Events;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The plannings' page, as the window draws it (D792 to D798).</summary>
public sealed class PlanningViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static NodeCall Step(string node, params (string Key, JsonNode? Value)[] values)
    {
        return new NodeCall(node, values.ToImmutableSortedDictionary(value => value.Key, value => value.Value, StringComparer.Ordinal));
    }

    private static BehaviorAsset List(string name, params NodeCall[] steps)
    {
        return BehaviorSequences.Write(new BehaviorAsset { Id = AssetLibrary.NewId(), Name = name }, new BehaviorSequence([.. steps], StepRepeat.Once));
    }

    private static async Task<string> ProfileAsync(AssetLibrary library, string name, params NodeCall[] steps)
    {
        var behavior = await library.SaveAsync(List(name, steps), TestContext.Current.CancellationToken);

        return (await library.SaveAsync(new ProfileAsset { Id = AssetLibrary.NewId(), Name = name, Behavior = behavior.Id }, TestContext.Current.CancellationToken)).Id;
    }

    [Fact]
    public async Task APlanningPlaysItsProfilesShowsThemOnTheDaysLineAndIsTakenUpWhereItWasCut()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var library = host.Services.GetRequiredService<AssetLibrary>();
        var variables = host.Services.GetRequiredService<CharacterVariables>();
        var harvest = await ProfileAsync(library, "Récolte du frêne", Step("note", ("Text", "récolte")));
        var dungeon = await ProfileAsync(library, "Donjon de la soirée", Step("wait", ("Seconds", 3_600)));
        var night = await library.SaveAsync(
            List(
                "Ma soirée",
                Step(BehaviorSequences.PlayProfile, ("Profile", harvest), ("Minutes", 90)),
                Step(BehaviorSequences.PlayProfile, ("Profile", dungeon), ("OnFailure", nameof(StepFailure.Skip))) with { Repeat = StepRepeat.Until(Step("fights.won", ("Count", 25))) },
                Step("note", ("Text", "fini"))),
            cancellation);
        var (_, bot) = await _play.EnterAsync(301, TestPlay.MapId);

        host.Services.GetRequiredService<EventBook>().Note(new KeptEvent { Kind = EventKind.Failed, At = _play.Time.GetUtcNow(), LastAt = _play.Time.GetUtcNow(), AccountId = bot.Key.AccountId, CharacterId = bot.Key.CharacterId, Name = "Testeur", Activity = "Vente" });

        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(PlanningViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowPlanning();

            var planning = main.Planning;

            Assert.Equal("Ma soirée", Assert.Single(planning.Plannings).Name);
            Assert.Equal(["Récolte du frêne", "Donjon de la soirée", "Écrire une note"], planning.Steps.Select(step => step.Name));
            Assert.Equal("1 h 30 au plus · en cas d'échec : réessayer, puis passer", planning.Steps[0].Detail);
            Assert.Contains("jusqu'à : Au moins 25 combats gagnés", planning.Steps[1].Detail, StringComparison.Ordinal);
            Assert.Equal((0, true, false), (planning.Steps[0].From, planning.CanPlay, planning.CanResume));
            Shows(PlanningTab.Plan, "ready");

            planning.PlayCommand.Execute(null);
            await Waiting.UntilAsync(() => PlanProgress.Of(variables, bot.Key, night.Id)?.Steps is [{ End: StepEnd.Done }, { Began: not null }, _]);
            main.Refresh();
            planning.Refresh(null);

            Assert.True(planning.IsPlaying);
            Assert.Equal(["Terminé", "En cours", "À venir"], planning.Steps.Select(step => step.State));
            Shows(PlanningTab.Plan, "playing");

            // Cut in its second step: it is taken up there, and the first is not played again.
            planning.StopPlayingCommand.Execute(null);
            await bot.Activity!.Completion.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            main.Refresh();
            planning.Refresh(null);
            Assert.Equal((false, "Reprendre à l'étape 2"), (planning.IsPlaying, planning.ResumeText));

            planning.ShowTabCommand.Execute(PlanningTab.Day);
            Assert.Contains("Reprendre Ma soirée à l'étape 2", planning.Left, StringComparison.Ordinal);
            Assert.StartsWith("Testeur : Vente", planning.Stuck, StringComparison.Ordinal);
            Shows(PlanningTab.Day, "day");

            planning.ShowTabCommand.Execute(PlanningTab.Plan);
            planning.ResumeCommand.Execute(null);
            await Waiting.UntilAsync(() => bot.Activity is { IsOver: false } && PlanProgress.Of(variables, bot.Key, night.Id) is { ResumeAt: null });
            Assert.Single(bot.Journal.All().OfType<D3B.Bot.Journal.NoteEntry>(), note => note.Text == "récolte");
            bot.Activity!.Stop();
            await bot.Activity.Completion.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            main.Refresh();

            planning.ShowTabCommand.Execute(PlanningTab.Stop);
            Assert.Equal(StopScope.Everyone, Assert.Single(planning.Stop.Choices, choice => choice.IsOn).Scope);
            planning.Stop.Choices.Single(choice => choice.Scope is StopScope.Computer).ChooseCommand.Execute(null);
            Assert.True(planning.Stop.CanWait);
            Shows(PlanningTab.Stop, "stop");

            // A new planning opens in the steps' editor, its profile still to choose.
            await planning.AddCommand.ExecuteAsync(null);
            main.Refresh();
            Assert.Equal("choisir un profil", Assert.Single(main.Sequences.Open).Steps[0].Parts.Single(part => part.Field is not null && part.Text.StartsWith("choisir", StringComparison.Ordinal)).Text);
            Dispatcher.UIThread.RunJobs();
            Drawings.Draw(window, "planning-editor");
            main.ShowPlanning();
            planning.ShowTabCommand.Execute(PlanningTab.Plan);
            Assert.Equal((false, "L'étape 1 n'a pas de profil : choisis-en un dans l'éditeur des étapes."), (planning.CanPlay, planning.Problem));
            window.Close();

            return true;

            void Shows(PlanningTab tab, string name)
            {
                planning.ShowTabCommand.Execute(tab);

                foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
                {
                    localizer.Use(language);
                    main.Refresh();
                    Dispatcher.UIThread.RunJobs();

                    var view = window.GetVisualDescendants().OfType<PlanningView>().Single(page => page.IsEffectivelyVisible);

                    Assert.Empty(Layouts.Cut(window, view, $"planning-{name}-{localizer.Culture.TwoLetterISOLanguageName}"));
                }

                localizer.Use(Localizer.French);
                main.Refresh();
            }
        }, cancellation);
    }

    [Fact]
    public void WindowsSaysNothingUntilAskedAndHidesTheNamesUnlessAskedToo()
    {
        var path = _directory.Combine("preferences.json");
        var events = new D3B.App.ViewModels.Events.EventsViewModel(new Localizer(Localizer.French), new Toasts(), AppPreferences.Load(path));

        Assert.Null(events.NoticeOf("Ana-Lou a fini.", ["Ana", "Ana-Lou"]));

        events.SaysInWindows = true;

        Assert.Equal("Un personnage a fini.", events.NoticeOf("Ana-Lou a fini.", ["Ana", "Ana-Lou"]));

        events.ShowsNames = true;

        Assert.Equal("Ana-Lou a fini.", events.NoticeOf("Ana-Lou a fini.", ["Ana", "Ana-Lou"]));
        Assert.Equal(new NoticeChoice(true, true), AppPreferences.Load(path).Notices);
    }
}
