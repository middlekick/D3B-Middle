using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Activities;
using D3B.Bot.Dungeons;
using D3B.Bot.Fights;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Settings;
using D3B.Data.Challenges;
using D3B.Data.Dungeons;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.ViewModels;

public sealed class DungeonSettingsTests
{
    [Fact]
    public void ADungeonsProfileWaitsForADungeonThenHolds()
    {
        var services = new ServiceCollection();

        DungeonsModule.Register(services);

        var definition = Assert.Single(services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());
        var dungeons = new DungeonCatalog(
            new Dungeon[] { new(1, 52_011, 20, 30, 10, 10, true, 0, 1, 0, 0, 0, 0, 0, 0), new(7, 52_017, 60, 70, 20, 20, false, 1, 1, 0, 0, 0, 0, 0, 0) },
            new long[] { 11, 21 },
            default,
            default,
            default,
            default,
            default,
            default,
            default);
        string[] completions = ["TM=1,0", "SAg0", "Sa=0,hc0"];
        string[] activations = ["", "", ""];
        var challenges = new ChallengeCatalog(new Challenge[] { new(1, 742, 1, 1, 1, 0, 0, 0), new(5, 743, 1, 1, 5, 0, 0, 0), new(33, 744, 1, 1, 33, 0, 0, 0) }, default, completions, activations);
        var game = new GameReferences(TestReferences.Atlas(), TestReferences.Jobs(), TestReferences.Items(), dungeons: dungeons, challenges: challenges);
        var localizer = new Localizer(Localizer.English);
        var draft = Assert.IsType<DungeonSettings>(definition.Settings.CreateDefault());
        var editor = new SettingsEditor(definition.Settings, draft, game, new GameNames(null, localizer), localizer);
        var field = editor.Sections.SelectMany(section => section.Fields).OfType<GamesFieldViewModel>().Single(games => games.Definition.Kind is SettingKind.Dungeon);

        Assert.True(editor.HasProblems);
        Assert.Equal([1, 7], field.Available.Select(option => (int)option.Value).Order());

        field.ToAdd = field.Available.Single(option => (int)option.Value == 7);

        Assert.Equal([7], draft.Dungeons);
        Assert.False(editor.HasProblems);

        // The challenges chosen show, and are asked for, only once the profile chooses them itself (D638).
        var play = editor.Sections.SelectMany(section => section.Fields).OfType<ChoiceFieldViewModel>().Single(choice => choice.Definition.Key == nameof(DungeonSettings.Challenges));

        play.Selected = play.Options.Single(option => ChallengePlay.Chosen.Equals(option.Value));

        Assert.True(editor.HasProblems);

        var list = editor.Sections.SelectMany(section => section.Fields).OfType<GamesFieldViewModel>().Single(games => games.Definition.Kind is SettingKind.Challenge);

        Assert.Equal([(1, "Easy"), (5, "Hard")], list.Available.Select(option => ((int)option.Value, option.Detail!)));

        list.ToAdd = list.Available[1];

        Assert.Equal([5], draft.ChosenChallenges);
        Assert.False(editor.HasProblems);
    }
}
