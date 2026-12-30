using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Activities;
using D3B.Bot.Harvesting;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.ViewModels;

/// <summary>A profile's settings in categories, the rare ones folded under "Advanced" and counted when they differ from the model (D415).</summary>
[UiThread]
public sealed class SettingsCategoriesTests
{
    private static SettingsEditor Edit(HarvestSettings draft, HarvestSettings? defaults = null, Localizer? localizer = null)
    {
        var harvest = new ServiceCollection();

        HarvestingModule.Register(harvest);

        var definition = Assert.Single(harvest.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());
        localizer ??= new Localizer(Localizer.English);

        var game = new GameReferences(TestReferences.Atlas(), TestReferences.Jobs(), TestReferences.Items());

        return new SettingsEditor(definition.Settings, draft, game, new GameNames(null, localizer), localizer, defaults: defaults);
    }

    private static string[] Keys(IEnumerable<SettingFieldViewModel> fields)
    {
        return [.. fields.Where(field => field.IsVisible).Select(field => field.Definition.Key)];
    }

    [Fact]
    public void AProfileHasACategoryForEachTopicKeepingItsSettingsInViewApartFromItsAdvancedOnes()
    {
        var editor = Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] });
        var (what, where, bank, fights) = (editor.Sections[0], editor.Sections[1], editor.Sections[2], editor.Sections[4]);

        Assert.Equal(["What", "Where", "Bank", "Care", "Fights", "Captures", "If something goes wrong"], editor.Sections.Select(section => section.Title));
        Assert.Equal(["Mode", "Resources"], Keys(what.InView));
        Assert.False(what.HasAdvanced);
        Assert.Equal(["Place", "Area", "SubAreas"], Keys(where.InView));
        Assert.Equal(["IsolatedMaps", "SafeJourneys", "UseZaaps", "ZaapSaving"], Keys(where.Advanced));
        Assert.Equal(["DepositTo"], Keys(bank.InView));
        Assert.Equal(["OwnBanking", "Deposit", "KeepEquipment", "OpenBags"], Keys(bank.Advanced));

        // Fights are settled once: the category shows its title alone, which says how many rare settings it hides (D695).
        Assert.Empty(Keys(fights.InView));
        Assert.Equal((true, false), (fights.IsVisible, fights.HasBody));
        Assert.Contains("AiFights", Keys(fights.Advanced));
        Assert.Equal($"{fights.AdvancedCount} more settings", fights.FoldText);

        // An archmonster met on the way may be captured though no monster is attacked (D711); the fights not the AI's, none
        // is: a category with nothing to settle hides.
        Assert.True(editor.Sections[5].IsVisible);
        Assert.False(Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash], AiFights = false }).Sections[5].IsVisible);
        Assert.Equal(["AfterFight", "AfterLostFight", "RestartAfterFailure"], Keys(editor.Sections[6].Advanced));
        Assert.Equal(editor.Sections.Count, editor.Sections.Select(section => section.Look.Icon).Distinct().Count());
        Assert.All(editor.Sections, section => Assert.Equal(section.Fields.Count, section.InView.Count + section.Advanced.Count));
    }

    [Fact]
    public void ARareSettingThatDiffersFromTheModelIsCountedOnTheButtonAndItsCategoryIsMarked()
    {
        var model = new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] };
        var draft = new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] };
        var editor = Edit(draft, model);
        var where = editor.Sections[1];

        Assert.Equal((0, false), (where.AdvancedChanged, where.HasChanges));
        Assert.DoesNotContain("changed", editor.MoreText, StringComparison.Ordinal);
        Assert.False(where.IsAdvancedOpen);

        ((NumberFieldViewModel)editor.FieldOf("ZaapSaving")!).Value = 12;

        Assert.Equal((1, true), (where.AdvancedChanged, where.HasChanges));
        Assert.EndsWith(") · 1 changed", editor.MoreText, StringComparison.Ordinal);
        Assert.Equal(1, editor.ChangedCount);
        Assert.False(where.IsAdvancedOpen);

        ((FlagFieldViewModel)editor.FieldOf("IsolatedMaps")!).Value = true;

        Assert.EndsWith(") · 2 changed", editor.MoreText, StringComparison.Ordinal);

        ((NumberFieldViewModel)editor.FieldOf("ZaapSaving")!).Value = model.ZaapSaving;
        ((FlagFieldViewModel)editor.FieldOf("IsolatedMaps")!).Value = false;

        Assert.Equal((0, false), (where.AdvancedChanged, where.HasChanges));
        Assert.DoesNotContain("changed", editor.MoreText, StringComparison.Ordinal);
    }

    [Fact]
    public void TheButtonIsNamedInFrenchAndCountsOnlyTheRareSettingsThatShow()
    {
        var model = new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash], OwnBanking = true, FullAt = 80 };
        var draft = new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash], OwnBanking = true, FullAt = 60 };
        var editor = Edit(draft, model, new Localizer(Localizer.French));
        var bank = editor.Sections[2];

        Assert.Equal("Banque", bank.Title);
        Assert.EndsWith(") · 1 modifié", editor.MoreText, StringComparison.Ordinal);
        Assert.StartsWith("Plus de réglages (", editor.MoreText, StringComparison.Ordinal);

        ((FlagFieldViewModel)editor.FieldOf("OwnBanking")!).Value = false;

        // The share of pods hides with the rule it belongs to and is no longer counted; the rule itself now differs from the model.
        Assert.Equal(["OwnBanking", "Deposit", "KeepEquipment", "OpenBags"], Keys(bank.Advanced));
        Assert.EndsWith(") · 1 modifié", editor.MoreText, StringComparison.Ordinal);
    }

    [Fact]
    public void GoingOnFullHidesTheRestOfTheBanking()
    {
        // The owner's choice (D578): neither the bank nor the chest, so what goes there and when no longer show.
        var editor = Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash], OwnBanking = true, DepositTo = HarvestDepositPlace.GoOnFull });
        var bank = editor.Sections[2];

        Assert.Equal(["DepositTo"], Keys(bank.InView));
        Assert.Equal(["OpenBags"], Keys(bank.Advanced));
    }

    [Fact]
    public void TheMapsAZaapMustSaveHideWithTheZaapsAndTheZaapsShowWhateverTheBanking()
    {
        var editor = Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] });
        var where = editor.Sections[1];

        ((FlagFieldViewModel)editor.FieldOf("UseZaaps")!).Value = false;

        Assert.Equal(["IsolatedMaps", "SafeJourneys", "UseZaaps"], Keys(where.Advanced));
    }

    [Fact]
    public void TheFoldOpensByTheHandAndOpensByItselfWhenAnAdvancedSettingHasAProblem()
    {
        var editor = Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] });
        var where = editor.Sections[1];

        Assert.False(where.ShowsAdvanced);

        editor.ToggleMoreCommand.Execute(null);

        Assert.True(where.ShowsAdvanced);
        Assert.Equal("Fewer settings", editor.MoreText);

        editor.ToggleMoreCommand.Execute(null);

        Assert.False(where.ShowsAdvanced);

        // An empty number is no value: the fold shows it, whatever the hand left.
        ((NumberFieldViewModel)editor.FieldOf("ZaapSaving")!).Value = null;

        Assert.False(where.IsAdvancedOpen);
        Assert.True(where.ShowsAdvanced);
        Assert.True(editor.HasProblems);
    }

    [Fact]
    public void ACategoryOpensAloneByItsTitleAndTheButtonThenOpensTheOthers()
    {
        var editor = Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] });
        var (where, care) = (editor.Sections[1], editor.Sections[3]);

        care.ToggleCommand.Execute(null);

        Assert.Equal((true, "Fold"), (care.HasBody, care.FoldText));
        Assert.Equal((false, false), (where.ShowsAdvanced, editor.ShowsMore));

        editor.ToggleMoreCommand.Execute(null);

        Assert.True(where.ShowsAdvanced && care.ShowsAdvanced && editor.ShowsMore);

        editor.ToggleMoreCommand.Execute(null);

        Assert.False(where.ShowsAdvanced || care.ShowsAdvanced || editor.ShowsMore);
    }

    [Fact]
    public void ACategoryWhoseAdvancedSettingsAllHideHasNoFold()
    {
        var editor = Edit(new HarvestSettings { Mode = HarvestMode.List, Resources = [TestReferences.Ash] });

        Assert.False(editor.Sections[0].HasAdvanced);
        Assert.True(editor.Sections[1].HasAdvanced);

        var mode = (ChoiceFieldViewModel)editor.FieldOf("Mode")!;

        mode.Selected = mode.Options.Single(option => option.Value.Equals(HarvestMode.ByProfession));

        Assert.True(editor.Sections[0].HasAdvanced);
    }
}
