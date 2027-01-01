using D3B.App.Hosting;
using D3B.App.Localization;

namespace D3B.App.Controls.Tables;

/// <summary>A table's columns as the owner set them: their widths, those shown, and the one the rows are sorted by (D819).</summary>
internal sealed class TableLayout
{
    /// <summary>The space between two columns.</summary>
    public const double Spacing = 8;

    /// <summary>The least width of a column.</summary>
    public const double Least = 36;

    /// <summary>The most width of one.</summary>
    public const double Most = 400;

    private readonly string _name;
    private readonly AppPreferences? _preferences;
    private readonly Dictionary<string, double> _widths;
    private readonly HashSet<string> _hidden;

    /// <summary>Gets the columns, in order.</summary>
    public IReadOnlyList<TableColumn> Columns { get; }

    /// <summary>Gets the column the rows are sorted by, or <see langword="null"/> for the page's own order.</summary>
    public string? Sort { get; private set; }

    /// <summary>Gets whether from the greatest.</summary>
    public bool IsDescending { get; private set; }

    /// <summary>Gets what is called once the order changed.</summary>
    public Action? Sorted { get; init; }

    /// <summary>Raised when the columns changed, their order included.</summary>
    public event EventHandler? Changed;

    /// <summary>Initializes a new instance of the <see cref="TableLayout"/> class.</summary>
    /// <param name="name">The table's name, by which it is kept.</param>
    /// <param name="preferences">Where it is kept, or <see langword="null"/> to keep nothing.</param>
    /// <param name="columns">The columns, in order.</param>
    public TableLayout(string name, AppPreferences? preferences, params TableColumn[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);

        _name = name;
        _preferences = preferences;
        Columns = columns;

        var kept = preferences?.Tables.GetValueOrDefault(name);

        _widths = new Dictionary<string, double>(kept?.Widths ?? new Dictionary<string, double>());
        _hidden = [.. kept?.Hidden ?? []];
        Sort = columns.Any(column => column.Sorts && column.Key == kept?.Sort) ? kept!.Sort : null;
        IsDescending = Sort is not null && kept!.IsDescending;
    }

    /// <summary>Gets whether a column shows.</summary>
    /// <param name="column">The column.</param>
    /// <returns>Whether it does.</returns>
    public bool IsShown(TableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return !column.Hides || !_hidden.Contains(column.Key);
    }

    /// <summary>Gets a column's width.</summary>
    /// <param name="column">The column.</param>
    /// <returns>It, or its share for one that stretches.</returns>
    public double WidthOf(TableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return !column.Stretches && column.Title.Length > 0 && _widths.TryGetValue(column.Key, out var width) && double.IsFinite(width) ? Math.Clamp(width, Least, Most) : column.Width;
    }

    /// <summary>Gives a column another width.</summary>
    /// <param name="column">The column.</param>
    /// <param name="width">The width.</param>
    public void Resize(TableColumn column, double width)
    {
        ArgumentNullException.ThrowIfNull(column);

        _widths[column.Key] = Math.Round(Math.Clamp(width, Least, Most));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Hides a column, or shows it again.</summary>
    /// <param name="column">The column.</param>
    public void Toggle(TableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        if (!_hidden.Remove(column.Key) && column.Hides)
            _hidden.Add(column.Key);

        Keep();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sorts the rows by a column, then from its greatest, then in the page's own order again.</summary>
    /// <param name="column">The column.</param>
    public void SortBy(TableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        (Sort, IsDescending) = Sort != column.Key ? (column.Key, false) : IsDescending ? (null, false) : (column.Key, true);
        Keep();
        Changed?.Invoke(this, EventArgs.Empty);
        Sorted?.Invoke();
    }

    /// <summary>Gives the columns their first widths back, all shown, in the page's own order.</summary>
    public void Reset()
    {
        _widths.Clear();
        _hidden.Clear();
        (Sort, IsDescending) = (null, false);
        Keep();
        Changed?.Invoke(this, EventArgs.Empty);
        Sorted?.Invoke();
    }

    /// <summary>Keeps the table as it is, once a width is no longer being changed.</summary>
    public void Keep()
    {
        _preferences?.RememberTable(_name, _widths.Count is 0 && _hidden.Count is 0 && Sort is null ? null : new TableChoice(new Dictionary<string, double>(_widths), [.. _hidden], Sort, IsDescending));
    }

    /// <summary>Puts rows in the order chosen.</summary>
    /// <typeparam name="T">A row.</typeparam>
    /// <param name="rows">The rows, in the page's own order, which two equal ones keep.</param>
    /// <param name="by">Gets what a row holds in a column, a text or a number; those that hold nothing come last either way.</param>
    /// <returns>Them, in order.</returns>
    public IEnumerable<T> Order<T>(IEnumerable<T> rows, Func<T, string, IComparable?> by)
    {
        if (Sort is not { } key)
            return rows;

        var compare = Comparer<IComparable?>.Create((left, right) => left is string one && right is string other ? Localizer.Instance.Culture.CompareInfo.Compare(one, other, System.Globalization.CompareOptions.IgnoreCase) : Comparer<IComparable?>.Default.Compare(left, right));
        var known = rows.OrderBy(row => by(row, key) is null);

        return IsDescending ? known.ThenByDescending(row => by(row, key), compare) : known.ThenBy(row => by(row, key), compare);
    }
}
