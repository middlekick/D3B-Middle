using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.Bot.Characters;
using D3B.Bot.Harvesting;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.World;

/// <summary>The best loop for the resources ticked on the world map: what it should bring, beside what the nearest map each time would, and the zone and the profile it makes (D707).</summary>
internal sealed partial class WorldCircuitViewModel : ObservableObject
{
    private const int MostNamed = 3;

    private readonly Localizer _localizer;
    private readonly Func<CharacterState?> _character;
    private IServiceProvider? _services;
    private HarvestCircuit? _best;
    private List<int> _items = [];
    private CancellationTokenSource? _search;

    /// <summary>Gets whether a loop is being sought.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    public partial bool IsSearching { get; private set; }

    /// <summary>Gets whether a search ended, with a loop or without.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    public partial bool HasAnswer { get; private set; }

    /// <summary>Gets what the loop is, or why there is none.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets the kamas an hour, said.</summary>
    [ObservableProperty]
    public partial string Kamas { get; private set; } = "";

    /// <summary>Gets the resources an hour, said.</summary>
    [ObservableProperty]
    public partial string Gathered { get; private set; } = "";

    /// <summary>Gets what the harvest did until then, and how much more the loop brings.</summary>
    [ObservableProperty]
    public partial string Former { get; private set; } = "";

    /// <summary>Gets the bank, the zaap, what corrected the reckoning and what it leaves out, a line each.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Notes { get; private set; } = [];

    /// <summary>Gets whether a loop was found, which a zone can be made of.</summary>
    [ObservableProperty]
    public partial bool HasLoop { get; private set; }

    /// <summary>Gets whether the panel shows.</summary>
    public bool IsOpen => IsSearching || HasAnswer;

    /// <summary>Gets or sets what makes the zone and the profile of a loop: its name, its maps in order and its resources.</summary>
    public Func<string, IReadOnlyList<long>, IReadOnlyList<int>, Task>? Make { get; set; }

    /// <summary>Initializes a new instance of the <see cref="WorldCircuitViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="character">Gets the character the loop is for, or none.</param>
    public WorldCircuitViewModel(Localizer localizer, Func<CharacterState?> character)
    {
        _localizer = localizer;
        _character = character;
    }

    /// <summary>Gives the panel the host's services.</summary>
    /// <param name="services">The services.</param>
    public void Use(IServiceProvider? services)
    {
        _services = services;
    }

    /// <summary>Reckons what the runs played say of a loop: those whose loot was mostly the resources asked for, each beside what its own way of going about should have brought.</summary>
    /// <param name="runs">The runs kept.</param>
    /// <param name="items">The resources asked for.</param>
    /// <param name="former">The loop's forerunner, or <see langword="null"/> for none.</param>
    /// <param name="best">The loop, which a run in one of its sub-areas is taken to have followed, or <see langword="null"/> for none.</param>
    /// <returns>The share of the reckoning the runs brought, and how long they lasted.</returns>
    internal static (double Share, TimeSpan Played) Played(IEnumerable<RunRecord> runs, IReadOnlyCollection<int> items, HarvestCircuit? former, HarvestCircuit? best)
    {
        double brought = 0;
        var played = TimeSpan.Zero;

        foreach (var run in runs)
        {
            var asked = run.Items.Where(pair => items.Contains(pair.Key)).Sum(pair => pair.Value);

            if (asked <= 0 || asked * 2 < run.Items.Values.Sum())
                continue;

            var followed = former is null || (best is not null && run.SubAreaId is { } place && best.SubAreas.Contains(place)) ? best : former;

            // In hours of the reckoning: the runs of a loop and those before it count alike.
            if (followed is not { ItemsPerHour: > 0 })
                continue;

            brought += asked / followed.ItemsPerHour;
            played += (run.EndedAt ?? run.LastAt) - run.StartedAt;
        }

        return played <= TimeSpan.Zero ? (1, TimeSpan.Zero) : (HarvestCircuits.Corrected(1, brought, played), played);
    }

    /// <summary>Seeks the best loop for resources, and shows it.</summary>
    /// <param name="items">The resources.</param>
    /// <returns>A task that completes once it shows.</returns>
    public async Task SeekAsync(IReadOnlyList<int> items)
    {
        if (_services?.GetService<HarvestCircuits>() is not { } circuits || items.Count is 0)
            return;

        if (_search is { } former)
            await former.CancelAsync().ConfigureAwait(true);

        using var search = new CancellationTokenSource();

        _search = search;
        _items = [.. items];
        HasAnswer = false;
        IsSearching = true;

        var state = _character();
        var prices = _services.GetService<PriceBook>()?.For(state?.ServerId).Prices;

        try
        {
            var plan = await Task.Run(() => circuits.Find(items, state, prices is null ? new Dictionary<int, long>() : prices, DateTimeOffset.UtcNow, search.Token), search.Token).ConfigureAwait(true);

            if (_search == search)
                Show(plan, state);
        }
        catch (OperationCanceledException)
        {
            // Another search took its place, or the panel was closed.
        }
        finally
        {
            if (_search == search)
            {
                _search = null;
                IsSearching = false;
            }
        }
    }

    private void Show(HarvestCircuitPlan plan, CharacterState? state)
    {
        var notes = new List<string>();
        var (share, played) = Played(_services?.GetService<RunBook>()?.Runs ?? [], _items, plan.Former, plan.Best);

        _best = plan.Best?.At(share);
        HasLoop = _best is not null;

        if (_best is { } best)
        {
            Summary = _localizer.Format("CircuitSummary", best.Maps.Length, best.Changes, Said(best.Lap), SubAreas(best));
            Kamas = best.KamasPerHour > 0 ? _localizer.Format("CircuitKamas", Rounded(best.KamasPerHour)) : _localizer["CircuitNoPrice"];
            Gathered = _localizer.Format("CircuitItems", Rounded(best.ItemsPerHour)) + " : " + string.Join(", ", best.Items.OrderByDescending(pair => pair.Value).Take(MostNamed).Select(pair => $"{Name(pair.Key)} {Rounded(pair.Value)}"));
            Former = plan.Former?.At(share) is { } former ? FormerSaid(best, former) : _localizer["CircuitNoFormer"];

            if (best.Zaap is { } zaap)
                notes.Add(_localizer.Format("CircuitZaap", zaap.Changes));

            if (best.BankChanges is { } bank)
                notes.Add(best.BanksPerHour is { } trips ? _localizer.Format("CircuitBank", bank, trips.ToString("0.#", _localizer.Culture)) : _localizer.Format("CircuitBankFar", bank));

            notes.Add(played > TimeSpan.Zero ? _localizer.Format("CircuitCorrected", Said(played), (share * 100).ToString("0", _localizer.Culture)) : _localizer["CircuitNotCorrected"]);
        }
        else
        {
            Summary = _localizer["CircuitNone"];
            Kamas = Gathered = Former = "";
        }

        if (state is null)
            notes.Add(_localizer["CircuitNoCharacter"]);

        Leave("CircuitTooHigh", plan.TooHigh);
        Leave("CircuitUnplaced", plan.Unplaced);

        if (_best is { KamasPerHour: > 0 })
            Leave("CircuitUnpriced", plan.Unpriced);

        Notes = notes;
        HasAnswer = true;

        void Leave(string key, IReadOnlyList<int> left)
        {
            if (left.Count > 0)
                notes.Add(_localizer.Format(key, string.Join(", ", left.Select(Name))));
        }
    }

    private string FormerSaid(HarvestCircuit best, HarvestCircuit former)
    {
        var (now, before) = best.KamasPerHour > 0 && former.KamasPerHour > 0 ? (best.KamasPerHour, former.KamasPerHour) : (best.ItemsPerHour, former.ItemsPerHour);
        var more = before > 0 ? Math.Round(((now / before) - 1) * 100) : 0;

        return _localizer.Format("CircuitFormer", SubAreas(former), Rounded(former.KamasPerHour), Rounded(former.ItemsPerHour), more.ToString("+0;-0;0", _localizer.Culture));
    }

    private string Rounded(double value)
    {
        return Math.Round(value).ToString("N0", _localizer.Culture);
    }

    private string Said(TimeSpan span)
    {
        return span.TotalHours >= 1 ? _localizer.Format("CircuitHours", (int)span.TotalHours, span.Minutes) : _localizer.Format("CircuitMinutes", Math.Max(1, Math.Round(span.TotalMinutes)));
    }

    private string SubAreas(HarvestCircuit circuit)
    {
        var names = circuit.SubAreas.Take(MostNamed).Select(id => _services?.GetService<GameWorld>()?.Atlas.TryGetSubArea(id, out var subArea) is true ? Text(subArea.NameId) : null).OfType<string>();

        return string.Join(", ", names) + (circuit.SubAreas.Length > MostNamed ? "…" : "");
    }

    private string Name(int item)
    {
        return (_services?.GetService<GameTables>()?.Items.TryGetItem(item, out var known) is true ? Text(known.NameId) : null) ?? "#" + item.ToString(CultureInfo.InvariantCulture);
    }

    private string? Text(int nameId)
    {
        return _services?.GetService<GameTexts>() is { } texts && texts.TryGet(_localizer.GameLanguage, nameId, out var name) ? name : null;
    }

    [RelayCommand]
    private async Task MakeZoneAsync()
    {
        if (_best is not { } best || Make is not { } make)
            return;

        // A resource the loop gives none of stays out of the profile, which would send the bot looking for it.
        List<int> items = [.. _items.Where(best.Items.ContainsKey)];
        var name = _localizer.Format("CircuitName", string.Join(", ", items.OrderByDescending(item => best.Items[item]).Take(MostNamed).Select(Name)) + (items.Count > MostNamed ? "…" : ""));

        await make(name, best.Maps, items).ConfigureAwait(true);
        Close();
    }

    [RelayCommand]
    private void Close()
    {
        _search?.Cancel();
        _search = null;
        IsSearching = false;
        HasAnswer = false;
    }
}
