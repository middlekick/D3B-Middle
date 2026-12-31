using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.Bot.Ledgers;

namespace D3B.App.ViewModels.AppSettings;

/// <summary>What the bots may spend, all together: the limits of the settings, and the switch the status bar shows (D751).</summary>
internal sealed partial class SpendingViewModel : ObservableObject
{
    /// <summary>What the page suggests for a day.</summary>
    public const long SuggestedPerDay = 200_000;

    /// <summary>What the page suggests for a session.</summary>
    public const long SuggestedPerSession = 100_000;

    private readonly Localizer _localizer;
    private readonly AppPreferences? _preferences;
    private SpendingGate? _live;
    private bool _changed;
    private bool _remembers;

    /// <summary>Gets the row of the switch.</summary>
    public SettingsRowViewModel CutRow { get; }

    /// <summary>Gets the row of the day's limit.</summary>
    public SettingsRowViewModel PerDayRow { get; }

    /// <summary>Gets the row of a session's limit.</summary>
    public SettingsRowViewModel PerSessionRow { get; }

    /// <summary>Gets the row of a character's limit.</summary>
    public SettingsRowViewModel PerCharacterRow { get; }

    /// <summary>Gets the rows, which the search reads.</summary>
    public IReadOnlyList<SettingsRowViewModel> Rows => [CutRow, PerDayRow, PerSessionRow, PerCharacterRow];

    /// <summary>Gets the most a limit can be, for the boxes.</summary>
    public decimal Most { get; } = 1_000_000_000_000;

    /// <summary>Gets or sets whether nothing is to be spent for now.</summary>
    [ObservableProperty]
    public partial bool IsCut { get; set; }

    /// <summary>Gets or sets the most kamas spent in a day; emptied, none.</summary>
    [ObservableProperty]
    public partial decimal? PerDay { get; set; }

    /// <summary>Gets or sets the most kamas a session spends; emptied, none.</summary>
    [ObservableProperty]
    public partial decimal? PerSession { get; set; }

    /// <summary>Gets or sets the most kamas a character spends in a day; emptied, the day's limit alone.</summary>
    [ObservableProperty]
    public partial decimal? PerCharacter { get; set; }

    /// <summary>Gets what the status bar says of the purchases.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = "";

    /// <summary>Gets what a click on it does.</summary>
    [ObservableProperty]
    public partial string Tip { get; private set; } = "";

    /// <summary>Gets whether the search keeps a row.</summary>
    public bool IsShown => Rows.Any(row => row.IsShown);

    /// <summary>Gets whether nothing may be spent for want of a limit.</summary>
    public bool HasNoLimit => PerDay is not > 0 || PerSession is not > 0;

    /// <summary>Gets whether anything differs from the defaults.</summary>
    public bool IsChanged => IsCut || PerDay is > 0 || PerSession is > 0 || PerCharacter is > 0;

    /// <summary>Gets or sets what the status bar opens when no limit is set: the settings.</summary>
    public Action? ShowLimits { get; set; }

    /// <summary>Gets or sets what is told that a limit changed.</summary>
    public Action? Changed { get; set; }

    /// <summary>Initializes a new instance of the <see cref="SpendingViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="preferences">Where the limits are kept.</param>
    /// <param name="stored">The limits kept.</param>
    public SpendingViewModel(Localizer localizer, AppPreferences? preferences, SpendingGate stored)
    {
        _localizer = localizer;
        _preferences = preferences;
        CutRow = new SettingsRowViewModel(localizer, "SettingSpendingCut");
        PerDayRow = new SettingsRowViewModel(localizer, "SettingSpendingPerDay");
        PerSessionRow = new SettingsRowViewModel(localizer, "SettingSpendingPerSession");
        PerCharacterRow = new SettingsRowViewModel(localizer, "SettingSpendingPerCharacter");
        Show(stored);
    }

    /// <summary>Says today's purchases again, once the host runs.</summary>
    /// <param name="live">The bots' limits, if the host runs.</param>
    public void Refresh(SpendingGate? live)
    {
        if (_live is null && live is not null)
        {
            // Changed while the host got ready, the page's limits win; else the bots', which its command line may have set.
            _live = live;

            if (_changed)
                Use();
            else
                Show(live);
        }

        Say();
    }

    /// <summary>Says again whether a row shows, after a search.</summary>
    public void Searched()
    {
        OnPropertyChanged(nameof(IsShown));
    }

    partial void OnIsCutChanged(bool value)
    {
        Use();
    }

    partial void OnPerDayChanged(decimal? value)
    {
        Use();
    }

    partial void OnPerSessionChanged(decimal? value)
    {
        Use();
    }

    partial void OnPerCharacterChanged(decimal? value)
    {
        Use();
    }

    private void Show(SpendingGate gate)
    {
        _remembers = false;
        (IsCut, PerDay, PerSession, PerCharacter) = (gate.IsCut, Math.Min(gate.PerDay, Most), Math.Min(gate.PerSession, Most), Math.Min(gate.PerCharacter, Most));
        _remembers = true;
        OnPropertyChanged(nameof(HasNoLimit));
        Say();
    }

    private void Use()
    {
        if (!_remembers)
            return;

        var gate = _live ?? new SpendingGate(TimeProvider.System);

        (gate.IsCut, gate.PerDay, gate.PerSession, gate.PerCharacter) = (IsCut, Of(PerDay), Of(PerSession), Of(PerCharacter));
        _changed = true;
        _preferences?.RememberHost(gate.ToConfiguration());
        OnPropertyChanged(nameof(HasNoLimit));
        Say();
        Changed?.Invoke();

        long Of(decimal? kamas)
        {
            return (long)Math.Clamp(kamas ?? 0, 0, Most);
        }
    }

    private void Say()
    {
        Text = IsCut ? _localizer["SpendingCut"]
            : HasNoLimit ? _localizer["SpendingNone"]
            : _localizer.Format("SpendingToday", Number(_live?.Today ?? 0), Number((long)PerDay!));
        Tip = _localizer[HasNoLimit ? "SpendingNoneTip" : IsCut ? "SpendingCutTip" : "SpendingTodayTip"];
    }

    private string Number(long kamas)
    {
        return kamas.ToString("N0", _localizer.Culture);
    }

    [RelayCommand]
    private void Toggle()
    {
        if (HasNoLimit && !IsCut)
            ShowLimits?.Invoke();
        else
            IsCut = !IsCut;
    }

    [RelayCommand]
    private void Suggest()
    {
        (PerDay, PerSession) = (SuggestedPerDay, SuggestedPerSession);
    }
}
