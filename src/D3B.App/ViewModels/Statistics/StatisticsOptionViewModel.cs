namespace D3B.App.ViewModels.Statistics;

/// <summary>A choice of one of the statistics' filters (D743).</summary>
/// <param name="Key">What it keeps, or <see langword="null"/> to keep everything.</param>
/// <param name="Name">Its name.</param>
internal sealed record StatisticsOptionViewModel(string? Key, string Name)
{
    /// <inheritdoc/>
    public override string ToString()
    {
        return Name;
    }
}
