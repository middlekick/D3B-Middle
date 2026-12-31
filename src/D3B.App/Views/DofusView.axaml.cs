using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The Dofus, what each gives, the quests on its way and the run that does them (D716).</summary>
internal sealed partial class DofusView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="DofusView"/> class.</summary>
    public DofusView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
