using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>A line of the item shown: its value against what it may be, and whether the runes go for it (D671).</summary>
internal sealed partial class SmithmagicLineViewModel : ObservableObject
{
    private readonly Action<SmithmagicLineViewModel> _aimed;

    /// <summary>Gets the line.</summary>
    public JetLine Line { get; }

    /// <summary>Gets the characteristic's name.</summary>
    public string Name { get; }

    /// <summary>Gets its value.</summary>
    public string Value { get; }

    /// <summary>Gets the least and the most it is rolled at.</summary>
    public string Range { get; }

    /// <summary>Gets what it weighs.</summary>
    public string Weight { get; }

    /// <summary>Gets what the line needs.</summary>
    public string State { get; }

    /// <summary>Gets the line, as a share of its most, from 0 to 100.</summary>
    public double Share { get; }

    /// <summary>Gets the goal, as a share of the line's most, or <see langword="null"/> for a line no rune betters.</summary>
    public double? Goal { get; }

    /// <summary>Gets whether the line is at its goal.</summary>
    public bool IsReached { get; }

    /// <summary>Gets whether the line is under its goal.</summary>
    public bool IsMissing => CanAim && !IsReached;

    /// <summary>Gets whether a rune may better it.</summary>
    public bool CanAim => !Line.IsPenalty && !Line.IsExotic;

    /// <summary>Gets whether it is at its most, or above.</summary>
    public bool IsGood => CanAim && Line.Value >= Line.Max;

    /// <summary>Gets whether the item lacks it.</summary>
    public bool IsLost => CanAim && Line.Value < Line.Min;

    /// <summary>Gets or sets whether the runes go for it.</summary>
    [ObservableProperty]
    public partial bool IsAimed { get; set; }

    /// <summary>Initializes a new instance of the <see cref="SmithmagicLineViewModel"/> class.</summary>
    /// <param name="line">The line.</param>
    /// <param name="name">The characteristic's name.</param>
    /// <param name="range">The least and the most it is rolled at.</param>
    /// <param name="weight">What it weighs.</param>
    /// <param name="goal">The value aimed at.</param>
    /// <param name="state">What the line needs.</param>
    /// <param name="isAimed">Whether the runes go for it.</param>
    /// <param name="aimed">Told as the player changes it.</param>
    public SmithmagicLineViewModel(JetLine line, string name, string range, string weight, int goal, string state, bool isAimed, Action<SmithmagicLineViewModel> aimed)
    {
        Line = line;
        Name = name;
        Value = (line.IsPenalty ? "-" : "") + line.Value;
        Range = range;
        Weight = weight;
        State = state;
        Share = CanAim ? Math.Clamp(100.0 * line.Value / line.Max, 0, 100) : 0;
        Goal = CanAim ? Math.Clamp(100.0 * goal / line.Max, 0, 100) : null;
        IsReached = CanAim && line.Value >= goal;
        IsAimed = isAimed && CanAim;
        _aimed = aimed;
    }

    partial void OnIsAimedChanged(bool value)
    {
        // Null while the constructor sets it.
        _aimed?.Invoke(this);
    }
}
