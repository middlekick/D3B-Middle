using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls.WorldMaps;
using D3B.App.Localization;
using D3B.Bot.Interactives;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Data.WorldMaps;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.World;

/// <summary>The gathered resources the world map shows, chosen job by job (D691).</summary>
/// <remarks>
/// Where they stand comes from the maps of the pack and from what D3B learned of their graphics: the client does not say what a
/// graphic gives, so a resource no bot came across yet is on no map. The maps are read once, off the interface's thread.
/// </remarks>
internal sealed partial class WorldResourcesViewModel : ObservableObject
{
    // Above every hint: they are asked for by name.
    private const int Priority = 110;

    private readonly Localizer _localizer;
    private Dictionary<int, HashSet<(int World, int X, int Y)>> _squares = [];
    private GameTables? _tables;
    private GameTexts? _texts;
    private GameWorld? _atlas;
    private GraphicPlaces? _places;
    private GraphicSkills? _skills;
    private CultureInfo? _culture;
    private int _learned = -1;
    private int _world;
    private bool _batching;

    /// <summary>Gets the reading under way, or the last one.</summary>
    public Task Reading { get; private set; } = Task.CompletedTask;

    /// <summary>Gets the gathering jobs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable))]
    public partial IReadOnlyList<WorldJobViewModel> Jobs { get; private set; } = [];

    /// <summary>Gets the job whose resources are listed.</summary>
    [ObservableProperty]
    public partial WorldJobViewModel? Selected { get; private set; }

    /// <summary>Gets what the map shows.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<WorldMapHint> Visible { get; private set; } = [];

    /// <summary>Gets how many resources are ticked, beside the menu's name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTicked))]
    public partial int Ticked { get; private set; }

    /// <summary>Gets whether the maps are being read.</summary>
    [ObservableProperty]
    public partial bool IsReading { get; private set; }

    /// <summary>Gets whether some resource is ticked.</summary>
    public bool HasTicked => Ticked > 0;

    /// <summary>Gets or sets what seeks the best loop for the resources ticked (D707).</summary>
    public Func<IReadOnlyList<int>, Task>? Seek { get; set; }

    /// <summary>Gets whether there are resources to show.</summary>
    public bool IsAvailable => Jobs.Count > 0;

    /// <summary>Initializes a new instance of the <see cref="WorldResourcesViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public WorldResourcesViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    private static Dictionary<int, HashSet<(int World, int X, int Y)>> Locate(IReadOnlyList<IGrouping<int, Skill>> items, WorldMapIndex index, GraphicPlaces places, GraphicSkills skills)
    {
        var squares = new Dictionary<int, HashSet<(int World, int X, int Y)>>();

        foreach (var item in items)
        {
            var found = new HashSet<(int World, int X, int Y)>();

            foreach (var map in places.MapsOffering(item.Select(skill => skill.Id).ToHashSet(), skills))
            {
                // An inside is on no world map of its own: a mine's ore shows where the mine is entered (D706).
                if (index.TryPlace(map, out var layer, out var x, out var y))
                    found.Add((layer, x, y));
            }

            squares[item.Key] = found;
        }

        return squares;
    }

    /// <summary>Reads the host's services, once it runs.</summary>
    /// <param name="services">The services.</param>
    public void Use(IServiceProvider? services)
    {
        _tables = services?.GetService<GameTables>();
        _texts = services?.GetService<GameTexts>();
        _atlas = services?.GetService<GameWorld>();
        _places = services?.GetService<GraphicPlaces>();
        _skills = services?.GetService<GraphicSkills>();
        Relabel();
    }

    /// <summary>Shows the resources of another world.</summary>
    /// <param name="world">The world's id.</param>
    public void UseLayer(int world)
    {
        _world = world;
        Count();
        Rebuild();
    }

    /// <summary>Says the names again, in the language chosen.</summary>
    public void Relabel()
    {
        if (_tables is not { } tables || _localizer.Culture.Equals(_culture))
            return;

        _culture = _localizer.Culture;

        var icons = GameIcons.Of(tables);
        var on = Jobs.SelectMany(job => job.Resources).Where(resource => resource.IsOn).Select(resource => resource.ItemId).ToHashSet();
        var chosen = Selected?.Id;

        _batching = true;
        Jobs =
        [
            .. Gathered(tables).GroupBy(item => item.First().JobId)
                .Select(job => new WorldJobViewModel(
                    job.Key,
                    tables.Jobs.TryGetJob(job.Key, out var read) ? Say(read.NameId) : "#" + job.Key.ToString(CultureInfo.InvariantCulture),
                    icons?.Job(job.Key),
                    [
                        .. job.Select(item => new WorldResourceViewModel(item.Key, tables.Items.TryGetItem(item.Key, out var held) ? Say(held.NameId) : "#" + item.Key.ToString(CultureInfo.InvariantCulture), icons?.Item(item.Key), item.Min(skill => skill.MinLevel), Rebuild) { IsOn = on.Contains(item.Key) })
                            .OrderBy(resource => resource.Level)
                            .ThenBy(resource => resource.Name, StringComparer.CurrentCultureIgnoreCase),
                    ],
                    Select))
                .OrderBy(job => job.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
        _batching = false;

        if ((Jobs.FirstOrDefault(job => job.Id == chosen) ?? (Jobs.Count > 0 ? Jobs[0] : null)) is { } shown)
            Select(shown);

        Count();
        Rebuild();
    }

    /// <summary>Says what a resource under the pointer is.</summary>
    /// <param name="hit">What lies under the pointer.</param>
    /// <returns>The words, or <see langword="null"/> when the hit is no resource.</returns>
    public string? Describe(WorldMapHit hit)
    {
        return hit.Kind is WorldMapHitKind.Hint && int.TryParse(hit.Id, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) && id < 0 && -id <= Visible.Count
            ? _localizer.Format("WorldHudHintLevel", Visible[-id - 1].Name, Visible[-id - 1].Category, Visible[-id - 1].Level, _localizer.Format("Coordinates", Visible[-id - 1].X, Visible[-id - 1].Y))
            : null;
    }

    private static List<IGrouping<int, Skill>> Gathered(GameTables tables)
    {
        return [.. tables.Jobs.Skills.ToArray().Where(skill => skill.GatheredItemId > 0 && skill.JobId > Job.Base).GroupBy(skill => skill.GatheredItemId)];
    }

    private string Say(int nameId)
    {
        return _texts is not null && _texts.TryGet(_localizer.GameLanguage, nameId, out var name) ? name : "#" + nameId.ToString(CultureInfo.InvariantCulture);
    }

    private void Select(WorldJobViewModel job)
    {
        foreach (var other in Jobs)
            other.IsSelected = other == job;

        Selected = job;
    }

    /// <summary>Reads where the resources stand, the first time their menu opens and once more is learned.</summary>
    public void Open()
    {
        if (_tables is not { } tables || _atlas is not { } world || _places is not { } places || _skills is not { } skills || IsReading || _learned == skills.Count)
            return;

        _learned = skills.Count;
        Reading = ReadAsync(Gathered(tables), world, places, skills);
    }

    private async Task ReadAsync(List<IGrouping<int, Skill>> items, GameWorld world, GraphicPlaces places, GraphicSkills skills)
    {
        IsReading = true;

        try
        {
            _squares = await Task.Run(() => Locate(items, new WorldMapIndex(world.Atlas), places, skills)).ConfigureAwait(true);
        }
        finally
        {
            IsReading = false;
        }

        Count();
        Rebuild();
    }

    private void Count()
    {
        foreach (var resource in Jobs.SelectMany(job => job.Resources))
        {
            var count = _squares.TryGetValue(resource.ItemId, out var squares) ? squares.Count(square => square.World == _world) : 0;

            resource.Count = count > 0 ? count.ToString("N0", _localizer.Culture) : "–";
        }
    }

    private void Rebuild()
    {
        if (_batching)
            return;

        var marks = new List<WorldMapHint>();

        foreach (var job in Jobs)
        {
            foreach (var resource in job.Resources.Where(resource => resource.IsOn))
            {
                foreach (var (_, x, y) in _squares.GetValueOrDefault(resource.ItemId, []).Where(square => square.World == _world))
                    marks.Add(new WorldMapHint(-marks.Count - 1, resource.Name, job.Name, resource.Level, x, y, Priority, () => resource.Icon));
            }
        }

        Ticked = Jobs.Sum(job => job.Resources.Count(resource => resource.IsOn));
        Visible = marks;
    }

    /// <summary>Ticks the resources ticked the last time, and finds where they are.</summary>
    /// <param name="items">The items gathered.</param>
    public void Tick(IReadOnlyList<int> items)
    {
        if (items.Count is 0)
            return;

        Tick(Jobs.SelectMany(job => job.Resources).Where(resource => items.Contains(resource.ItemId)), true);
        Open();
    }

    private void Tick(IEnumerable<WorldResourceViewModel> resources, bool isOn)
    {
        _batching = true;

        foreach (var resource in resources)
            resource.IsOn = isOn;

        _batching = false;
        Rebuild();
    }

    [RelayCommand]
    private void TickJob()
    {
        if (Selected is { } job)
            Tick(job.Resources, !job.Resources.All(resource => resource.IsOn));
    }

    [RelayCommand]
    private Task SeekLoop()
    {
        return Seek?.Invoke([.. Jobs.SelectMany(job => job.Resources).Where(resource => resource.IsOn).Select(resource => resource.ItemId)]) ?? Task.CompletedTask;
    }

    [RelayCommand]
    private void Clear()
    {
        Tick(Jobs.SelectMany(job => job.Resources), false);
    }
}
