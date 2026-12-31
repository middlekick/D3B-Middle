using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Statistics;

/// <summary>A filter of the statistics: the runs of one server, one profile, one zone and so on (D743).</summary>
internal sealed partial class StatisticsFilterViewModel : ObservableObject
{
    private readonly Func<RunRecord, IEnumerable<string>> _keysOf;
    private readonly Action _changed;
    private bool _isListing;

    /// <summary>Gets the text that names it.</summary>
    public string NameKey { get; }

    /// <summary>Gets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    /// <summary>Gets its choices, everything first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChoice))]
    public partial IReadOnlyList<StatisticsOptionViewModel> Options { get; private set; } = [];

    /// <summary>Gets or sets the choice.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Selected { get; set; }

    /// <summary>Gets what the runs kept have, or <see langword="null"/> for every run.</summary>
    public string? Key { get; private set; }

    /// <summary>Gets whether it tells the runs apart, or already does.</summary>
    public bool HasChoice => Options.Count > 2 || Key is not null;

    /// <summary>Initializes a new instance of the <see cref="StatisticsFilterViewModel"/> class.</summary>
    /// <param name="nameKey">The text that names it.</param>
    /// <param name="keysOf">What a run has of it: one server, several items.</param>
    /// <param name="changed">Counts the runs again.</param>
    public StatisticsFilterViewModel(string nameKey, Func<RunRecord, IEnumerable<string>> keysOf, Action changed)
    {
        NameKey = nameKey;
        _keysOf = keysOf;
        _changed = changed;
    }

    /// <summary>Tells whether a run is kept.</summary>
    /// <param name="run">The run.</param>
    /// <returns>Whether it is.</returns>
    public bool Keeps(RunRecord run)
    {
        return Key is null || _keysOf(run).Contains(Key);
    }

    /// <summary>Lists what the runs have to choose from, in the language chosen.</summary>
    /// <param name="runs">Every run.</param>
    /// <param name="name">The filter's name.</param>
    /// <param name="all">The word for everything.</param>
    /// <param name="nameOf">Names a choice.</param>
    /// <param name="culture">The language.</param>
    public void List(IReadOnlyList<RunRecord> runs, string name, string all, Func<string, string> nameOf, CultureInfo culture)
    {
        _isListing = true;

        try
        {
            Name = name;
            List<StatisticsOptionViewModel> options = [new StatisticsOptionViewModel(null, all), .. runs.SelectMany(_keysOf).Distinct().Select(key => new StatisticsOptionViewModel(key, nameOf(key))).OrderBy(option => option.Name, StringComparer.Create(culture, true))];

            // The same choices made again would close the box being read.
            if (!options.SequenceEqual(Options))
                Options = options;

            Selected = Options.FirstOrDefault(option => option.Key == Key) ?? Options[0];
        }
        finally
        {
            _isListing = false;
        }
    }

    /// <summary>Keeps everything again.</summary>
    public void Clear()
    {
        Key = null;
        _isListing = true;
        Selected = Options.Count > 0 ? Options[0] : null;
        _isListing = false;
    }

    partial void OnSelectedChanged(StatisticsOptionViewModel? value)
    {
        // The box empties its choice while its list is made again.
        if (_isListing || value is null || value.Key == Key)
            return;

        Key = value.Key;
        _changed();
    }
}
