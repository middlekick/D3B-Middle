using Avalonia;
using Avalonia.Controls;

namespace D3B.App.Controls.Tables;

/// <summary>A table's row: each child in the column <see cref="Grid.ColumnProperty"/> says, as wide as the table's layout has it (D819).</summary>
internal class TableRow : Panel
{
    /// <summary>Defines the <see cref="Table"/> property.</summary>
    public static readonly StyledProperty<TableLayout?> TableProperty = AvaloniaProperty.Register<TableRow, TableLayout?>(nameof(Table));

    private bool _listens;

    /// <summary>Gets or sets the table's layout.</summary>
    public TableLayout? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    static TableRow()
    {
        AffectsMeasure<TableRow>(TableProperty);

        // A hidden column's child waits beside the row.
        ClipToBoundsProperty.OverrideDefaultValue<TableRow>(true);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TableProperty)
        {
            Listen(change.GetOldValue<TableLayout?>(), false);
            Listen(change.GetNewValue<TableLayout?>(), IsAttachedToTree);
            Arranged();
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        IsAttachedToTree = true;
        Listen(Table, true);
        Arranged();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        IsAttachedToTree = false;
        Listen(Table, false);
    }

    private bool IsAttachedToTree { get; set; }

    /// <summary>Called once the columns changed.</summary>
    protected virtual void Arranged()
    {
        InvalidateMeasure();
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        var widths = Widths(availableSize.Width);
        var height = 0.0;

        foreach (var child in Children)
        {
            child.Measure(new Size(widths.ElementAtOrDefault(Grid.GetColumn(child)).Width, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : widths.Count > 0 ? widths[^1].Left + widths[^1].Width : 0, height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var widths = Widths(finalSize.Width);

        foreach (var child in Children)
        {
            var (left, width) = widths.ElementAtOrDefault(Grid.GetColumn(child));

            child.Arrange(width > 0 ? new Rect(left, 0, width, finalSize.Height) : new Rect(-10_000, 0, 1, finalSize.Height));
        }

        return finalSize;
    }

    // Where each column starts and how wide it is, 0 for one hidden.
    private List<(double Left, double Width)> Widths(double available)
    {
        if (Table is not { } table)
            return [];

        var shown = table.Columns.Where(table.IsShown).ToList();
        var taken = shown.Where(column => !column.Stretches).Sum(table.WidthOf) + (TableLayout.Spacing * Math.Max(0, shown.Count - 1));
        var shares = shown.Where(column => column.Stretches).Sum(column => column.Width);
        var left = double.IsFinite(available) ? Math.Max(0, available - taken) : 200 * shares;
        var widths = new List<(double, double)>();
        var at = 0.0;

        foreach (var column in table.Columns)
        {
            if (!table.IsShown(column))
            {
                widths.Add((at, 0));

                continue;
            }

            var width = column.Stretches ? left * column.Width / shares : table.WidthOf(column);

            widths.Add((at, width));
            at += width + TableLayout.Spacing;
        }

        return widths;
    }

    private void Listen(TableLayout? table, bool listens)
    {
        if (table is null || listens == _listens)
            return;

        _listens = listens;

        if (listens)
            table.Changed += OnChanged;
        else
            table.Changed -= OnChanged;
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        Arranged();
    }
}
