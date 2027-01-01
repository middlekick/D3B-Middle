using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using D3B.App.Localization;

namespace D3B.App.Controls.Tables;

/// <summary>A table's titles: a click sorts, an edge dragged changes a width, and the menu chooses the columns (D819).</summary>
internal sealed class TableHeader : TableRow
{
    private TableLayout? _built;
    private readonly Dictionary<TableColumn, TextBlock> _arrows = [];

    /// <inheritdoc/>
    protected override void Arranged()
    {
        base.Arranged();

        if (Table is not { } table)
            return;

        if (_built != table)
            Build(table);

        foreach (var (column, arrow) in _arrows)
            arrow.Text = table.Sort != column.Key ? "" : table.IsDescending ? "▼" : "▲";
    }

    private static BindingBase Said(string key)
    {
        return (BindingBase)new TrExtension(key).ProvideValue(null!);
    }

    private void Build(TableLayout table)
    {
        _built = table;
        _arrows.Clear();
        Children.Clear();

        var hasStretched = false;

        for (var index = 0; index < table.Columns.Count; index++)
        {
            var column = table.Columns[index];

            hasStretched |= column.Stretches;

            Control? cell = column.HoldsMenu ? MenuOf(table) : column.Title.Length > 0 ? TitleOf(table, column, hasStretched) : null;

            if (cell is null)
                continue;

            Grid.SetColumn(cell, index);
            Children.Add(cell);
        }
    }

    private Grid TitleOf(TableLayout table, TableColumn column, bool isAfterStretched)
    {
        var title = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var arrow = new TextBlock { FontSize = 9, VerticalAlignment = VerticalAlignment.Center };
        var face = new Button { Classes = { "TableTitle" }, IsEnabled = column.Sorts, Content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), ColumnSpacing = 4, Children = { title, arrow } } };
        var cell = new Grid { Children = { face } };

        Grid.SetColumn(arrow, 1);
        title.Bind(TextBlock.TextProperty, Said(column.Title));
        face.Bind(AutomationProperties.NameProperty, Said(column.Title));
        face.Bind(ToolTip.TipProperty, Said(column.Title));
        face.Click += (_, _) => table.SortBy(column);
        _arrows[column] = arrow;

        if (column.Stretches)
            return cell;

        // Past the column that stretches, what moves as a width changes is the left edge.
        var edge = new Thumb { Classes = { "TableEdge" }, HorizontalAlignment = isAfterStretched ? HorizontalAlignment.Left : HorizontalAlignment.Right };

        edge.DragDelta += (_, e) => table.Resize(column, table.WidthOf(column) + (isAfterStretched ? -e.Vector.X : e.Vector.X));
        edge.DragCompleted += (_, _) => table.Keep();
        cell.Children.Add(edge);

        return cell;
    }

    private static Button MenuOf(TableLayout table)
    {
        var rows = new StackPanel();
        var button = new Button
        {
            Classes = { "Tool", "Small" },
            HorizontalAlignment = HorizontalAlignment.Right,
            Content = new TextBlock { Text = "⋯" },
            Flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight, FlyoutPresenterClasses = { "Bare" }, Content = new Border { Classes = { "MenuPopup" }, Padding = new Thickness(10), MinWidth = 180, Child = rows } },
        };

        button.Bind(AutomationProperties.NameProperty, Said("TableColumns"));
        button.Bind(ToolTip.TipProperty, Said("TableColumns"));

        foreach (var column in table.Columns.Where(column => column.Hides))
        {
            var box = new CheckBox { IsChecked = table.IsShown(column) };

            box.Bind(ContentControl.ContentProperty, Said(column.Title));
            box.Click += (_, _) => table.Toggle(column);
            table.Changed += (_, _) => box.IsChecked = table.IsShown(column);
            rows.Children.Add(box);
        }

        var reset = new Button { Classes = { "MenuRow" } };

        reset.Bind(ContentControl.ContentProperty, Said("TableReset"));
        reset.Click += (_, _) => table.Reset();
        rows.Children.Add(reset);

        return button;
    }
}
