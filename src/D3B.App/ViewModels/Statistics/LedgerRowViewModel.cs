namespace D3B.App.ViewModels.Statistics;

/// <summary>A line of the ledger: what one cause moved, one character's purse, or an operation (D741).</summary>
/// <param name="Name">What moved the kamas, or whose purse.</param>
/// <param name="Detail">What it is made of.</param>
/// <param name="Amount">The kamas, signed.</param>
/// <param name="IsGain">Whether they came in.</param>
/// <param name="IsLoss">Whether they went out.</param>
internal sealed record LedgerRowViewModel(string Name, string Detail, string Amount, bool IsGain = false, bool IsLoss = false);
