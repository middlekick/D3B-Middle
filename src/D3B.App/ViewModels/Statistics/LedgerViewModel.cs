using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Localization;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Storage.Ledgers;

namespace D3B.App.ViewModels.Statistics;

/// <summary>What moved the characters' kamas over the statistics' period, and what nothing explains (D741, D742).</summary>
internal sealed partial class LedgerViewModel : ObservableObject
{
    // The operations listed: the figures count them all.
    private const int MostListed = 200;

    private readonly Localizer _localizer;
    private IReadOnlyList<KeptOperation> _operations = [];
    private Func<KeptOperation, string> _nameOf = _ => "";
    private Func<int, string> _itemOf = _ => "";
    private Func<DateTimeOffset, DateTimeOffset> _local = at => at;

    /// <summary>Gets the figures at the top: the result, what came in, what went out, what nothing explains.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTileViewModel> Tiles { get; private set; } = [];

    /// <summary>Gets what each cause moved, what came in first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Natures { get; private set; } = [];

    /// <summary>Gets each character's purse, checked against its operations.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Purses { get; private set; } = [];

    /// <summary>Gets the operations, the latest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Operations { get; private set; } = [];

    /// <summary>Gets how many operations there are, those listed among them.</summary>
    [ObservableProperty]
    public partial string Count { get; private set; } = "";

    /// <summary>Gets whether the period has no operation.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets the kamas received.</summary>
    public long Received { get; private set; }

    /// <summary>Gets the kamas spent.</summary>
    public long Spent { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="LedgerViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public LedgerViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    /// <summary>Tells whether an operation is a gain or a loss: not a move of what was already held, nor what nothing explains.</summary>
    /// <param name="nature">What moved the kamas.</param>
    /// <returns>Whether it is.</returns>
    public static bool Counts(KamasNature nature)
    {
        return nature is not (KamasNature.Unexplained or KamasNature.Opening or KamasNature.Away or KamasNature.OwnExchange or KamasNature.Storage or KamasNature.Unsold);
    }

    /// <summary>Shows a period's operations.</summary>
    /// <param name="operations">The operations, the latest first.</param>
    /// <param name="nameOf">Names an operation's character.</param>
    /// <param name="itemOf">Names an item.</param>
    /// <param name="local">Tells a time by the machine's clock.</param>
    public void Show(IReadOnlyList<KeptOperation> operations, Func<KeptOperation, string> nameOf, Func<int, string> itemOf, Func<DateTimeOffset, DateTimeOffset> local)
    {
        (_operations, _nameOf, _itemOf, _local) = (operations, nameOf, itemOf, local);

        var moved = operations.Where(operation => operation.Nature is not (KamasNature.Opening or KamasNature.Unsold)).ToList();
        var counted = moved.Where(operation => Counts(operation.Nature)).ToList();
        var gap = moved.Where(IsGap).Sum(operation => operation.Amount);

        IsEmpty = operations.Count is 0;
        Received = counted.Where(operation => operation.Amount > 0).Sum(operation => operation.Amount);
        Spent = -counted.Where(operation => operation.Amount < 0).Sum(operation => operation.Amount);
        Count = moved.Count > MostListed ? _localizer.Format("StatisticsRunsListed", MostListed, Number(moved.Count)) : Number(moved.Count);
        Tiles =
        [
            new StatisticsTileViewModel(_localizer["LedgerResult"], Signed(Received - Spent), _localizer["LedgerResultDetail"]),
            new StatisticsTileViewModel(_localizer["LedgerReceived"], Number(Received), _localizer["LedgerReceivedDetail"]),
            new StatisticsTileViewModel(_localizer["LedgerSpent"], Number(Spent), _localizer["LedgerSpentDetail"]),
            new StatisticsTileViewModel(_localizer["LedgerGap"], Signed(gap), _localizer["LedgerGapDetail"]),
        ];
        Natures = [.. moved.GroupBy(operation => (operation.Nature, IsIn: operation.Amount > 0))
            .OrderByDescending(group => Counts(group.Key.Nature)).ThenByDescending(group => group.Sum(operation => operation.Amount))
            .Select(group => Row(NameOf(group.Key.Nature), DetailOf([.. group]), group.Sum(operation => operation.Amount), Counts(group.Key.Nature)))];
        Purses = [.. operations.Where(operation => operation.Purse is not null).GroupBy(operation => operation.Character).Select(PurseOf).OrderBy(row => row.Name, StringComparer.Create(_localizer.Culture, true))];
        Operations = [.. moved.Take(MostListed).Select(operation => Row(
            operation.ItemId is { } item ? $"{NameOf(operation.Nature)} · {operation.Quantity.ToString("N0", _localizer.Culture)} × {itemOf(item)}" : NameOf(operation.Nature),
            $"{local(operation.At).ToString("g", _localizer.Culture)} · {nameOf(operation)}{(operation.IsSeen ? "" : " · " + _localizer["LedgerDeduced"])}",
            operation.Amount,
            Counts(operation.Nature)))];
    }

    /// <summary>Gets every operation of the period, for a spreadsheet.</summary>
    /// <returns>The rows, their headers first.</returns>
    public IEnumerable<IReadOnlyList<object?>> Rows()
    {
        yield return [.. _localizer["LedgerCsvHeaders"].Split('|')];

        foreach (var operation in _operations)
            yield return [_local(operation.At), _nameOf(operation), operation.ServerId, NameOf(operation.Nature), operation.ItemId is { } item ? _itemOf(item) : null, operation.Quantity > 0 ? operation.Quantity : null, operation.Amount, operation.Purse, _localizer[operation.IsSeen ? "LedgerSeen" : "LedgerDeduced"], operation.RunId];
    }

    private static bool IsGap(KeptOperation operation)
    {
        return operation.Nature is KamasNature.Unexplained or KamasNature.Away;
    }

    private string DetailOf(List<KeptOperation> operations)
    {
        var nature = operations[0].Nature;

        return nature is KamasNature.Fight
            ? _localizer.Plural("LedgerFights", (int)operations.Sum(operation => operation.Quantity))
            : _localizer.Plural("LedgerOperations", operations.Count) + (Counts(nature) ? "" : " · " + _localizer["LedgerNotCounted"]);
    }

    // Its first purse plus every operation gives its last one: what is left is what nothing explains, said as such.
    private LedgerRowViewModel PurseOf(IGrouping<CharacterKey, KeptOperation> operations)
    {
        var (last, first) = (operations.First(), operations.Last());
        var gap = operations.Where(IsGap).Sum(operation => operation.Amount);
        var start = first.Nature is KamasNature.Opening ? first.Purse!.Value : first.Purse!.Value - first.Amount;

        return Row(_nameOf(last), _localizer.Format("LedgerPurse", Number(start), Number(last.Purse!.Value)), gap, false) with
        {
            Amount = gap is 0 ? _localizer["LedgerRight"] : _localizer.Format("LedgerGapOf", Signed(gap)),
        };
    }

    private LedgerRowViewModel Row(string name, string detail, long amount, bool counts)
    {
        return new LedgerRowViewModel(name, detail, Signed(amount), counts && amount > 0, counts && amount < 0);
    }

    private string NameOf(KamasNature nature)
    {
        return _localizer[$"Kamas{nature}"];
    }

    private string Number(long number)
    {
        return number.ToString("N0", _localizer.Culture);
    }

    private string Signed(long number)
    {
        return number.ToString("+#,0;-#,0;0", _localizer.Culture);
    }
}
