using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace D3B.App.Controls;

/// <summary>Two curves on the same field: what was read, its points marked, and what it is compared with, thinner (D755).</summary>
/// <remarks>Its points are shares of the field, from 0 to 1, the least at the bottom.</remarks>
internal sealed class PriceCurve : Control
{
    /// <summary>Defines the <see cref="Points"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<Point>?> PointsProperty = AvaloniaProperty.Register<PriceCurve, IReadOnlyList<Point>?>(nameof(Points));

    /// <summary>Defines the <see cref="Others"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<Point>?> OthersProperty = AvaloniaProperty.Register<PriceCurve, IReadOnlyList<Point>?>(nameof(Others));

    /// <summary>Defines the <see cref="Stroke"/> property.</summary>
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<PriceCurve, IBrush?>(nameof(Stroke));

    /// <summary>Defines the <see cref="OtherStroke"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OtherStrokeProperty = AvaloniaProperty.Register<PriceCurve, IBrush?>(nameof(OtherStroke));

    /// <summary>Gets or sets the curve's points.</summary>
    public IReadOnlyList<Point>? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    /// <summary>Gets or sets the points of the curve it is compared with.</summary>
    public IReadOnlyList<Point>? Others
    {
        get => GetValue(OthersProperty);
        set => SetValue(OthersProperty, value);
    }

    /// <summary>Gets or sets the curve's colour.</summary>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the other curve's colour.</summary>
    public IBrush? OtherStroke
    {
        get => GetValue(OtherStrokeProperty);
        set => SetValue(OtherStrokeProperty, value);
    }

    static PriceCurve()
    {
        AffectsRender<PriceCurve>(PointsProperty, OthersProperty, StrokeProperty, OtherStrokeProperty);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Draw(context, Others, OtherStroke, 1, false);
        Draw(context, Points, Stroke, 2, true);
    }

    private void Draw(DrawingContext context, IReadOnlyList<Point>? points, IBrush? brush, double thickness, bool isMarked)
    {
        if (points is null || brush is null)
            return;

        // The marks stay whole on the edges.
        const double Mark = 2.5;

        var (width, height) = (Math.Max(0, Bounds.Width - (2 * Mark)), Math.Max(0, Bounds.Height - (2 * Mark)));
        var placed = points.Select(point => new Point(Mark + (point.X * width), Mark + ((1 - point.Y) * height))).ToList();
        var pen = new Pen(brush, thickness);

        for (var index = 1; index < placed.Count; index++)
            context.DrawLine(pen, placed[index - 1], placed[index]);

        if (isMarked || placed.Count is 1)
        {
            foreach (var point in placed)
                context.DrawEllipse(brush, null, point, Mark, Mark);
        }
    }
}
