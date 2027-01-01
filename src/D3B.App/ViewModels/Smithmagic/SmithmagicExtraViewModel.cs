using System.Windows.Input;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>A line to push above its most, or one the item never has to put on it (D814).</summary>
/// <param name="Text">What it adds.</param>
/// <param name="Add">Sets it as a goal.</param>
internal sealed record SmithmagicExtraViewModel(string Text, ICommand Add);
