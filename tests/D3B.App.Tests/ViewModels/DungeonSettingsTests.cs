using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Activities;
using D3B.Bot.Dungeons;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Settings;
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
        var game = new GameReferences(TestReferences.Atlas(), TestReferences.Jobs(), TestReferences.Items(), dungeons: dungeons);
        var localizer = new Localizer(Localizer.English);
        var draft = Assert.IsType<DungeonSettings>(definition.Settings.CreateDefault());
        var editor = new SettingsEditor(definition.Settings, draft, game, new GameNames(null, localizer), localizer);
        var field = Assert.Single(editor.Sections.SelectMany(section => section.Fields).OfType<GamesFieldViewModel>());

        Assert.True(editor.HasProblems);
        Assert.Equal([1, 7], field.Available.Select(option => (int)option.Value).Order());

        field.ToAdd = field.Available.Single(option => (int)option.Value == 7);

        Assert.Equal([7], draft.Dungeons);
        Assert.False(editor.HasProblems);
    }
}
