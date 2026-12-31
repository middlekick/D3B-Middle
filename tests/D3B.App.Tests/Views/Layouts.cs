using Avalonia;
using Avalonia.Controls;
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
            window.Width = width;
            window.Height = height;
            Dispatcher.UIThread.RunJobs();
            Drawings.Draw(window, $"{name}-{width}x{height}");

            foreach (var button in page.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible))
            {
                var left = button.TranslatePoint(default, window)!.Value.X;
                var texts = button.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).ToList();

                if (left < 0 || left + button.Bounds.Width > window.ClientSize.Width + 0.5 || texts.Any(text => text.TextLayout.TextLines.Any(line => line.HasCollapsed) || text.TextLayout.Width > text.Bounds.Width + 0.5))
                    cut.Add($"{width}x{height}: {string.Join(' ', texts.Select(text => text.Text))}");
            }
        }

        return cut;
    }
}
