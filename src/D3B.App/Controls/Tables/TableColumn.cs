namespace D3B.App.Controls.Tables;

/// <summary>A column of a table (D819).</summary>
/// <param name="Key">What it is, by which the rows are sorted and its width kept.</param>
/// <param name="Title">The key of its title among the app's texts, empty for a column without one.</param>
/// <param name="Width">Its width at first, or its share of what is left for a column that stretches.</param>
internal sealed record TableColumn(string Key, string Title, double Width)
{
    /// <summary>Gets whether it shares the width the others leave.</summary>
    public bool Stretches { get; init; }

    /// <summary>Gets whether its title sorts the rows.</summary>
    public bool Sorts { get; init; } = true;

    /// <summary>Gets whether it may be hidden: the one that names the row may not.</summary>
    public bool Hides => Title.Length > 0 && !Stretches;

    /// <summary>Gets whether its title holds the menu of the columns.</summary>
    public bool HoldsMenu { get; init; }
}
