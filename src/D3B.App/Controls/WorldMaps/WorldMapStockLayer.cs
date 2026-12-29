using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace D3B.App.Controls.WorldMaps;

/// <summary>Draws over the world's squares how many elements each gives to gather: a number from near, a dot from far (D653).</summary>
internal static class WorldMapStockLayer
{
    private const double LeastWidthOfNumbers = 22;

    private static readonly IBrush _chip = new SolidColorBrush(Color.Parse("#05070A"), 0.72);
    private static readonly IBrush _seen = new SolidColorBrush(Colors.White);
    private static readonly IBrush _foretold = new SolidColorBrush(Color.Parse("#F2C063"));
    private static readonly IBrush _unknown = new SolidColorBrush(Color.Parse("#A7B0BC"));

    /// <summary>Draws the marks: white for a map a bot saw, amber for one foretold, a gray question mark for one unknown.</summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="scene">What the world's map draws.</param>
    /// <param name="mapWidth">A square's width on the screen.</param>
    /// <param name="rectOf">Where a square is on the screen.</param>
    /// <param name="view">The part of the screen drawn, the marks out of it left out.</param>
    /// <param name="typeface">The numbers' typeface.</param>
    public static void Draw(DrawingContext context, WorldMapScene scene, double mapWidth, Func<int, int, Rect> rectOf, Rect view, Typeface typeface)
    {
        foreach (var mark in scene.Stocks)
        {
            var rect = rectOf(mark.X, mark.Y);

            if (!rect.Intersects(view))
                continue;

            var brush = mark.Count is 0 ? _unknown : mark.IsSeen ? _seen : _foretold;

            if (mapWidth < LeastWidthOfNumbers)
            {
                // From afar only what gives something is worth a dot, larger where there is more.
                if (mark.Count > 0)
                {
                    var radius = Math.Clamp(mapWidth * (0.12 + (0.02 * Math.Min(mark.Count, 10))), 1.2, 6);

                    context.DrawEllipse(brush, null, rect.Center, radius, radius);
                }

                continue;
            }

            var text = new FormattedText(mark.Count is 0 ? "?" : mark.Count.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, Math.Clamp(mapWidth * 0.32, 10, 14), brush);
            var chip = new Rect(rect.Center.X - (text.Width / 2) - 4, rect.Center.Y - (text.Height / 2) - 1, text.Width + 8, text.Height + 2);

            context.DrawRectangle(_chip, null, chip, 5, 5);
            context.DrawText(text, new Point(rect.Center.X - (text.Width / 2), rect.Center.Y - (text.Height / 2)));
        }
    }
}
