using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>A line of the item shown: its value against what it may be, and what the runes do for it (D671, D814).</summary>
internal sealed partial class SmithmagicLineViewModel : ObservableObject
{
    private readonly int _start;

    /// <summary>Gets the line.</summary>
    public JetLine Line { get; }

    /// <summary>Gets the characteristic's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its value.</summary>
    public string Value => (Line.IsPenalty ? "-" : "") + Line.Value;

    /// <summary>Gets the least and the most it is rolled at.</summary>
    public required string Range { get; init; }

    /// <summary>Gets what the line needs.</summary>
    [ObservableProperty]
    public partial string State { get; set; } = "";

    /// <summary>Gets what the line is at once the runes passed, empty when they do not change it.</summary>
    [ObservableProperty]
    public partial string After { get; set; } = "";

    /// <summary>Gets the line, as a share of its most, from 0 to 100.</summary>
    public double Share => HasBar ? Math.Clamp(100.0 * Line.Value / Line.Max, 0, 100) : 0;

    /// <summary>Gets the goal, as a share of the line's most, or <see langword="null"/> for a line left as it is.</summary>
    public double? Mark => HasBar && Goal is { } goal ? Math.Clamp(100.0 * goal / Line.Max, 0, 100) : null;

    /// <summary>Gets whether the line has a most to be measured against.</summary>
    public bool HasBar => CanAim && !Line.IsExotic;

    /// <summary>Gets whether the line is at its goal.</summary>
    public bool IsReached => Goal is { } goal && Line.Value >= goal;

    /// <summary>Gets whether the line is under its goal.</summary>
    public bool IsMissing => Goal is { } goal && Line.Value < goal;

    /// <summary>Gets whether a rune may better it.</summary>
    public bool CanAim => !Line.IsPenalty;

    /// <summary>Gets whether its runes come first.</summary>
    [ObservableProperty]
    public partial bool IsFirst { get; set; }

    /// <summary>Gets or sets whether the runes go for it.</summary>
    public bool IsAimed
    {
        get => Goal is not null;
        set => Goal = value ? _start : null;
    }

    /// <summary>Gets or sets the value the runes go to, <see langword="null"/> to leave the line as it is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAimed), nameof(Typed), nameof(Mark), nameof(IsReached), nameof(IsMissing))]
    public partial int? Goal { get; set; }

    /// <summary>Gets or sets the goal as typed: a field emptied before another number changes nothing.</summary>
    public int? Typed
    {
        get => Goal;
        set => Goal = value ?? Goal;
    }

    /// <summary>Gets what is told as the player sets another goal.</summary>
    public required Action<SmithmagicLineViewModel> Aimed { get; init; }

    /// <summary>Gets what is told as the player puts it first, or no longer.</summary>
    public required Action<SmithmagicLineViewModel> Preferred { get; init; }

    /// <summary>Initializes a new instance of the <see cref="SmithmagicLineViewModel"/> class.</summary>
    /// <param name="line">The line.</param>
    /// <param name="goal">The value aimed at, <see langword="null"/> for a line left as it is.</param>
    /// <param name="start">The goal it starts from when it is aimed at again.</param>
    public SmithmagicLineViewModel(JetLine line, int? goal, int start)
    {
        Line = line;
        Goal = goal;
        _start = start;
    }

    partial void OnGoalChanged(int? value)
    {
        // Null while the constructor sets it.
        Aimed?.Invoke(this);
    }

    [RelayCommand]
    private void Prefer()
    {
        Preferred(this);
    }
}
