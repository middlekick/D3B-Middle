namespace D3B.App.ViewModels.Jobs;

/// <summary>What is to buy in one auction house (D790).</summary>
/// <param name="Name">The house.</param>
/// <param name="Total">What it all costs.</param>
/// <param name="Rows">The items.</param>
internal sealed record ShoppingGroupViewModel(string Name, string Total, IReadOnlyList<StuffRowViewModel> Rows);
