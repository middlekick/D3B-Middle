using System.Windows.Input;

namespace D3B.App.ViewModels.Stocks;

/// <summary>A rule of the owner's on what may leave, as the page lists it (D750).</summary>
/// <param name="Name">The item or the type.</param>
/// <param name="Detail">What is kept, for what, where and since when.</param>
/// <param name="CanRaise">Whether another reservation of the item is served before it.</param>
/// <param name="RaiseCommand">Has it served before.</param>
/// <param name="ReleaseCommand">Drops it.</param>
internal sealed record StockRuleViewModel(string Name, string Detail, bool CanRaise, ICommand RaiseCommand, ICommand ReleaseCommand);
