namespace D3B.App.ViewModels.Prices;

/// <summary>A line of one of the prices' filters.</summary>
/// <param name="Id">What it keeps; -1 for everything.</param>
/// <param name="Name">Its name.</param>
internal sealed record PriceChoiceViewModel(int Id, string Name)
{
    /// <summary>The identifier of the line that keeps everything.</summary>
    public const int Everything = -1;
}
