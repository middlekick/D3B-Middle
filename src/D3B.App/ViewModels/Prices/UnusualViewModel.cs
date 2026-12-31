using System.Windows.Input;

namespace D3B.App.ViewModels.Prices;

/// <summary>A sale or a purchase a bot left for its owner to agree to (D757).</summary>
/// <param name="Name">The lot.</param>
/// <param name="Detail">Its price, the usual one, who asked and when.</param>
/// <param name="AgreeCommand">Lets it be made for a day.</param>
/// <param name="RefuseCommand">Has it left alone for a day.</param>
internal sealed record UnusualViewModel(string Name, string Detail, ICommand AgreeCommand, ICommand RefuseCommand);
