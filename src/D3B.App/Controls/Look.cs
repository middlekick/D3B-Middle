using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace D3B.App.Controls;

/// <summary>An icon and the colour it is drawn in, one for an activity or for a topic of its settings (D695).</summary>
/// <param name="Icon">The icon's key.</param>
/// <param name="Tint">Its colour.</param>
internal readonly record struct Look(string Icon, IBrush Tint)
{
    private const double SoftOpacity = 0.18;

    /// <summary>Gets a soft background for the look's square, the same colour kept faint.</summary>
    public IBrush Soft => new ImmutableSolidColorBrush(((ISolidColorBrush)Tint).Color, SoftOpacity);
}
