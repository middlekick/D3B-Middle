using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.AppSettings;
using D3B.App.ViewModels.Teams;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Engine.Tactics;
using D3B.Storage.Accounts;
using D3B.Studio.Assets;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Characters;

/// <summary>How a character fights, and where each setting comes from: the settings, the character, its profile (D805).</summary>
internal sealed partial class FightSettingsViewModel : ObservableObject
{
    private static readonly PlacementRule[] _rules = [PlacementRule.Judged, PlacementRule.NearestEnemies, PlacementRule.FurthestFromEnemies];

    private readonly Localizer _localizer;
    private readonly CharacterKey _key;
    private readonly ProfilesViewModel _profiles;
    private readonly PlayedProfile _played;
    private readonly AppPreferences? _preferences;
    private Bots? _bots;
    private GameTables? _tables;
    private GameTexts? _texts;
    private AccountBook? _book;
    private IServiceProvider? _services;
    private (FightConduct General, FightChoice Choice, PlacementChoice Placement, ChallengePlay? Challenges, string? Profile, int? Breed, CultureInfo Culture)? _read;

    /// <summary>Gets the settings, each with where it comes from.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    public partial IReadOnlyList<FightSettingRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets a value indicating whether they are known: the bots run.</summary>
    public bool HasRows => Rows.Count > 0;

    /// <summary>Initializes a new instance of the <see cref="FightSettingsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="key">The character.</param>
    /// <param name="profiles">The profiles, whose choice goes before the character's.</param>
    /// <param name="preferences">Where the character's choice is kept, or null to keep none.</param>
    public FightSettingsViewModel(Localizer localizer, CharacterKey key, ProfilesViewModel profiles, AppPreferences? preferences)
    {
        _localizer = localizer;
        _key = key;
        _profiles = profiles;
        _played = new PlayedProfile(profiles);
        _preferences = preferences;
    }

    /// <summary>Reads what the character follows now.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _bots is null)
        {
            _services = services;
            _bots = services.GetService<Bots>();
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();
            _book = services.GetService<AccountBook>();
        }

        if (_bots is not { } bots)
            return;

        var known = _book?.Find(_key);
        var running = bots.All.FirstOrDefault(bot => bot.Key == _key)?.Activity is { IsOver: false } run ? run.Activity : null;
        var activity = running ?? _played.Of(known?.Profile, _services).Activity;
        var fights = activity is { FightsItsFights: true };
        var read = (bots.Conduct, bots.FightChoices.GetValueOrDefault(_key, FightChoice.Inherited), fights ? activity!.Placement : PlacementChoice.Settings, fights ? activity!.Challenges : (ChallengePlay?)null, known?.Profile, known?.BreedId, _localizer.Culture);

        if (_read == read)
            return;

        _read = read;
        Rows = RowsOf(read.Conduct, read.Item2, read.Item3, read.Item4, ProfileName(known?.Profile), known?.BreedId);
    }

    private List<FightSettingRowViewModel> RowsOf(FightConduct general, FightChoice choice, PlacementChoice placement, ChallengePlay? challenges, string profile, int? breed)
    {
        var followed = choice.Over(general);
        var rows = new List<FightSettingRowViewModel>
        {
            new(
                _localizer["SettingFightPlacementRow"],
                placement is PlacementChoice.Settings ? PlacementName(followed.Placement) : PlacementName(Enum.Parse<PlacementRule>(placement.ToString())),
                placement is PlacementChoice.Settings ? OriginOf(choice.Placement is not null) : profile,
                placement is PlacementChoice.Settings && choice.Placement is not null,
                [
                    Inherit(PlacementName(general.Placement), choice.Placement is null, () => choice with { Placement = null }),
                    .. _rules.Select(rule => Pick(PlacementName(rule), choice.Placement == rule, () => choice with { Placement = rule })),
                ]),
            Flag("FightSettingReady", general.ReadiesAtOnce, choice.ReadiesAtOnce, value => choice with { ReadiesAtOnce = value }),
            Flag("FightSettingSpectators", general.AllowsSpectators, choice.AllowsSpectators, value => choice with { AllowsSpectators = value }),
            new(
                _localizer["SettingFightSpellsRow"],
                SpellNames(followed.ExcludedSpells),
                OriginOf(choice.ExcludedSpells is not null),
                choice.ExcludedSpells is not null,
                [
                    Inherit(SpellNames(general.ExcludedSpells), choice.ExcludedSpells is null, () => choice with { ExcludedSpells = null }),
                    Pick(_localizer["FightSettingNoSpell"], choice.ExcludedSpells is { IsEmpty: true }, () => choice with { ExcludedSpells = [] }),
                    .. SpellsOf(breed).Select(spell => Pick(spell.Name, followed.ExcludedSpells.Contains(spell.Id), () => choice with { ExcludedSpells = Toggled(followed.ExcludedSpells, spell.Id) })),
                ]),
        };

        if (challenges is { } play)
            rows.Add(new FightSettingRowViewModel(_localizer["FightSettingChallenges"], _localizer[$"ChallengePlay{play}"], profile, IsOwn: false, []));

        return rows;

        FightSettingRowViewModel Flag(string name, bool value, bool? own, Func<bool?, FightChoice> with)
        {
            return new FightSettingRowViewModel(
                _localizer[name],
                YesNo(own ?? value),
                OriginOf(own is not null),
                own is not null,
                [Inherit(YesNo(value), own is null, () => with(null)), Pick(YesNo(true), own is true, () => with(true)), Pick(YesNo(false), own is false, () => with(false))]);
        }
    }

    private static ImmutableSortedSet<int> Toggled(ImmutableSortedSet<int> spells, int spell)
    {
        var without = spells.Remove(spell);

        return without.Count < spells.Count ? without : spells.Add(spell);
    }

    private TeamPickViewModel Inherit(string value, bool isOn, Func<FightChoice> choice)
    {
        return new TeamPickViewModel(_localizer["FightSettingInherit"], value, isOn, new RelayCommand(() => Use(choice())));
    }

    private TeamPickViewModel Pick(string name, bool isOn, Func<FightChoice> choice)
    {
        return new TeamPickViewModel(name, "", isOn, new RelayCommand(() => Use(choice())));
    }

    // The character's next fight reads it, and so does the app's next start.
    private void Use(FightChoice choice)
    {
        _bots?.Choose(_key, choice);
        _preferences?.RememberHost(choice.ToConfiguration(_key));
        Refresh(null);
    }

    private string OriginOf(bool isOwn)
    {
        return _localizer[isOwn ? "FightSettingOwn" : "FightSettingGeneral"];
    }

    private string ProfileName(string? profile)
    {
        return _profiles.Assets is { } assets && profile is not null && assets.Find<ProfileAsset>(profile) is { } found ? _localizer.Format("FightSettingProfile", found.Name) : _localizer["FightSettingActivity"];
    }

    private string PlacementName(PlacementRule rule)
    {
        return _localizer[rule switch { PlacementRule.NearestEnemies => "FightPlacementNearest", PlacementRule.FurthestFromEnemies => "FightPlacementFurthest", _ => "FightPlacementJudged" }];
    }

    private string YesNo(bool value)
    {
        return _localizer[value ? "FightSettingYes" : "FightSettingNo"];
    }

    private string SpellNames(ImmutableSortedSet<int> spells)
    {
        return spells.IsEmpty ? _localizer["FightSettingNoSpell"] : string.Join(", ", spells.Select(spell => SpellChoices.NameOf(spell, _tables, _texts, _localizer)));
    }

    private IEnumerable<(int Id, string Name)> SpellsOf(int? breed)
    {
        return _tables is { } tables && breed is { } own ? SpellChoices.Of(tables, _texts, _localizer, own).Select(spell => ((int)spell.Value, spell.Name)) : [];
    }
}
