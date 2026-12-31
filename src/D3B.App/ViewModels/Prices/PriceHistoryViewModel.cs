using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.Bot.Auctions;
using D3B.Bot.Prices;

namespace D3B.App.ViewModels.Prices;

/// <summary>What an item sold at in the auction house over a day, a week and a month (D755).</summary>
/// <remarks>A price ten times over or under the game's average is a mistake or a trap: it is left out of everything here.</remarks>
internal sealed partial class PriceHistoryViewModel : ObservableObject
{
    private const int MonthDays = 30;
    private const int WeekDays = 7;

    // Under this many readings, a mean says little.
    private const int FewReadings = 3;

    private readonly Localizer _localizer;
    private readonly IReadOnlyList<(DateOnly Day, long Price)> _averages;
    private readonly DateTime _now;
    private IReadOnlyList<(DateTime At, ImmutableArray<long> Lots)> _readings = [];

    /// <summary>Gets the item's name.</summary>
    public string Name { get; }

    /// <summary>Gets each lot size sold.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceHistoryRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets how many readings there are, and how far they can be trusted.</summary>
    [ObservableProperty]
    public partial string Trust { get; private set; } = "";

    /// <summary>Gets how many days the curve covers.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDay), nameof(IsWeek), nameof(IsMonth))]
    public partial int Days { get; private set; } = WeekDays;

    /// <summary>Gets the price of one object as read in the auction house, as shares of the field.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Point> Points { get; private set; } = [];

    /// <summary>Gets the game's average price, on the same field.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Point> Averages { get; private set; } = [];

    /// <summary>Gets the price at the top of the field.</summary>
    [ObservableProperty]
    public partial string Most { get; private set; } = "";

    /// <summary>Gets the price at its bottom.</summary>
    [ObservableProperty]
    public partial string Least { get; private set; } = "";

    /// <summary>Gets whether the curve covers a day.</summary>
    public bool IsDay => Days is 1;

    /// <summary>Gets whether it covers a week.</summary>
    public bool IsWeek => Days is WeekDays;

    /// <summary>Gets whether it covers a month.</summary>
    public bool IsMonth => Days is MonthDays;

    /// <summary>Gets the reading under way, for the tests to wait on.</summary>
    internal Task Loading { get; }

    /// <summary>Initializes a new instance of the <see cref="PriceHistoryViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="name">The item's name.</param>
    /// <param name="averages">The game's average prices of it, the oldest day first.</param>
    /// <param name="readings">Reads what the auction house showed.</param>
    /// <param name="now">The time, by the computer's clock.</param>
    public PriceHistoryViewModel(Localizer localizer, string name, IReadOnlyList<(DateOnly Day, long Price)> averages, Func<Task<IReadOnlyList<(DateTime At, ImmutableArray<long> Lots)>>> readings, DateTime now)
    {
        _localizer = localizer;
        _averages = averages;
        _now = now;
        Name = name;
        Loading = LoadAsync(readings);
    }

    /// <summary>Tells whether a price is near enough of the average to be believed.</summary>
    /// <param name="price">The price of the lot.</param>
    /// <param name="size">The lot's size.</param>
    /// <param name="average">The game's average price of one object, 0 when it has none.</param>
    /// <returns>Whether it is.</returns>
    internal static bool IsBelieved(long price, int size, long average)
    {
        return price > 0 && (average <= 0 || (price <= average * size * SellActivity.MostTimesAverage && price * SellActivity.MostTimesAverage >= average * size));
    }

    private async Task LoadAsync(Func<Task<IReadOnlyList<(DateTime At, ImmutableArray<long> Lots)>>> readings)
    {
        var average = _averages.Count > 0 ? _averages[^1].Price : 0;

        _readings = [.. (await readings().ConfigureAwait(true)).Select(read => (read.At, ImmutableArray.CreateRange(read.Lots.Zip(MarketPrice.Sizes, (price, size) => IsBelieved(price, size, average) ? price : 0L))))];

        var month = Since(MonthDays);

        Trust = month.Count is 0 ? _localizer["PriceHistoryNone"]
            : _localizer.Plural("PriceHistoryCount", month.Count) + (month.Count < FewReadings ? " · " + _localizer["PriceHistoryFew"] : "");
        Rows = [.. MarketPrice.Sizes.Select(Row).OfType<PriceHistoryRowViewModel>()];
        Trace();
    }

    private List<(DateTime At, ImmutableArray<long> Lots)> Since(int days)
    {
        return [.. _readings.Where(read => read.At > _now.AddDays(-days))];
    }

    private PriceHistoryRowViewModel? Row(int size, int index)
    {
        var sold = _readings.Where(read => read.Lots[index] > 0).Select(read => (read.At, Price: read.Lots[index])).ToList();

        return sold.Count is 0 ? null : new PriceHistoryRowViewModel(_localizer.Format("PriceHistoryLot", Number(size)), Number(sold[^1].Price), Mean(1), Mean(WeekDays), Mean(MonthDays));

        string Mean(int days)
        {
            var prices = sold.Where(read => read.At > _now.AddDays(-days)).Select(read => read.Price).ToList();

            return prices.Count is 0 ? "–" : _localizer.Format("PriceHistoryMean", Number((long)prices.Average()), Number(prices.Min()));
        }
    }

    private void Trace()
    {
        var start = _now.AddDays(-Days);
        var read = Since(Days).Select(reading => (reading.At, Price: reading.Lots.Zip(MarketPrice.Sizes).Where(lot => lot.First > 0).Select(lot => (double)lot.First / lot.Second).DefaultIfEmpty().Min())).Where(point => point.Price > 0).ToList();
        var averages = _averages.Select(average => (At: average.Day.ToDateTime(TimeOnly.MinValue), Price: (double)average.Price)).Where(point => point.At >= start.Date).ToList();
        var prices = read.Concat(averages).Select(point => point.Price).DefaultIfEmpty().ToList();
        var (least, most) = (prices.Min(), prices.Max());

        Points = [.. read.Select(Place)];
        Averages = [.. averages.Select(Place)];
        (Least, Most) = most > 0 ? (Number((long)least), Number((long)most)) : ("", "");

        Point Place((DateTime At, double Price) point)
        {
            return new Point(Math.Clamp((point.At - start) / (_now - start), 0, 1), most > least ? (point.Price - least) / (most - least) : 0.5);
        }
    }

    private string Number(long number)
    {
        return number.ToString("N0", _localizer.Culture);
    }

    [RelayCommand]
    private void Show(string days)
    {
        Days = int.Parse(days, CultureInfo.InvariantCulture);
        Trace();
    }
}
