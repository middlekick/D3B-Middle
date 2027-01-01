using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace D3B.App.Tests.Views;

/// <summary>Checks a page at the three sizes every new page holds in, in one language (D735).</summary>
internal static class Layouts
{
    private static readonly (int Width, int Height)[] _sizes = [(960, 600), (1280, 800), (1440, 900)];

    /// <summary>Draws a page at each size, and finds the buttons whose text is cut or that leave the window by a side.</summary>
    /// <param name="window">The window, shown.</param>
    /// <param name="page">The page checked, in the window.</param>
    /// <param name="name">What the drawings are named after.</param>
    /// <returns>What is cut, none when the page holds.</returns>
    public static List<string> Cut(Window window, Visual page, string name)
    {
        var cut = new List<string>();

        foreach (var (width, height) in _sizes)
        {
            // Larger texts ask for a larger window: it is never narrower than it lets itself be (D819).
            window.Width = Math.Max(width, window.MinWidth);
            window.Height = Math.Max(height, window.MinHeight);
            Dispatcher.UIThread.RunJobs();
            Drawings.Draw(window, $"{name}-{width}x{height}");

            foreach (var button in page.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible))
            {
                var left = button.TranslatePoint(default, window)!.Value.X;
                var texts = button.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).ToList();

                if (left < 0 || button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X > window.ClientSize.Width + 0.5 || texts.Any(text => text.TextLayout.TextLines.Any(line => line.HasCollapsed) || text.TextLayout.Width > text.Bounds.Width + 0.5))
                    cut.Add($"{width}x{height}: {string.Join(' ', texts.Select(text => text.Text))}");
            }
        }

        cut.AddRange(Nameless(page));

        return cut;
    }

    // What a screen reader would call « button »: a control said neither by its own name nor by a text in it (D819).
    private static IEnumerable<string> Nameless(Visual page)
    {
        return page.GetVisualDescendants().OfType<Control>()
            .Where(control => control is Button or TextBox or ComboBox or NumericUpDown or CalendarDatePicker && control.IsEffectivelyVisible && control.TemplatedParent is not (NumericUpDown or ComboBox or CalendarDatePicker or TextBox or Slider or ScrollViewer or ScrollBar or ButtonSpinner or Window))
            .Where(control => string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(control).GetName()) && !control.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text is { Length: > 0 }))
            .Select(control => $"nameless {control.GetType().Name} {control.Name} {string.Join('.', control.Classes)} in {control.FindAncestorOfType<UserControl>()?.GetType().Name}")
            .Distinct();
    }
}
