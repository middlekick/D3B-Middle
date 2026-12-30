using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Archmonsters;

namespace D3B.App.ViewModels.Archmonsters;

/// <summary>A soul of the archmonsters' tab (D714): who it is, where it is captured, and where the character is with it.</summary>
internal sealed partial class ArchmonsterRowViewModel : ObservableObject
{
    private readonly Action _picked;
    private readonly Action<ArchmonsterRowViewModel> _seek;

    /// <summary>Gets the soul.</summary>
    public SoulTarget Target { get; }

    /// <summary>Gets the monster's name.</summary>
    public string Name { get; }

    /// <summary>Gets its levels.</summary>
    public required string LevelText { get; init; }

    /// <summary>Gets the zones it lives in, or its dungeon.</summary>
    public required string Where { get; init; }

    /// <summary>Gets whose archmonster it is; empty for a guardian.</summary>
    public required string Origin { get; init; }

    /// <summary>Gets the quest's step that asks for it; empty for none.</summary>
    public required string StageText { get; init; }

    /// <summary>Gets whether it may be ticked: a guardian's dungeon is chosen by the run.</summary>
    public bool CanPick => !Target.IsGuardian;

    /// <summary>Gets whether it is an archmonster's, sought alone by its button.</summary>
    public bool CanSeek => !Target.IsGuardian && Target.SubAreas.Length > 0;

    /// <summary>Gets where the character is with it; <see langword="null"/> when none is in game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDone), nameof(IsMissing), nameof(IsHeld))]
    public partial SoulStanding? Standing { get; private set; }

    /// <summary>Gets the same in words, with how many are held.</summary>
    [ObservableProperty]
    public partial string StandingText { get; private set; } = "";

    /// <summary>Gets where and when it was last seen; empty for never.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WasSeen))]
    public partial string SeenText { get; set; } = "";

    /// <summary>Gets or sets whether it is ticked.</summary>
    [ObservableProperty]
    public partial bool IsPicked { get; set; }

    /// <summary>Gets whether it was given.</summary>
    public bool IsDone => Standing is SoulStanding.Given;

    /// <summary>Gets whether it is held.</summary>
    public bool IsHeld => Standing is SoulStanding.Held;

    /// <summary>Gets whether the quest lacks it.</summary>
    public bool IsMissing => Standing is SoulStanding.Missing;

    /// <summary>Gets whether a map showed it.</summary>
    public bool WasSeen => SeenText.Length > 0;

    /// <summary>Initializes a new instance of the <see cref="ArchmonsterRowViewModel"/> class.</summary>
    /// <param name="target">The soul.</param>
    /// <param name="name">The monster's name.</param>
    /// <param name="picked">Called as it is ticked or not.</param>
    /// <param name="seek">Seeks it alone.</param>
    public ArchmonsterRowViewModel(SoulTarget target, string name, Action picked, Action<ArchmonsterRowViewModel> seek)
    {
        Target = target;
        Name = name;
        _picked = picked;
        _seek = seek;
    }

    /// <summary>Says where the character is with it.</summary>
    /// <param name="standing">Where; <see langword="null"/> when no character is in game.</param>
    /// <param name="text">The same in words.</param>
    public void Say(SoulStanding? standing, string text)
    {
        Standing = standing;
        StandingText = text;
    }

    partial void OnIsPickedChanged(bool value)
    {
        _picked();
    }

    [RelayCommand]
    private void Pick()
    {
        if (CanPick)
            IsPicked = !IsPicked;
    }

    [RelayCommand]
    private void Seek()
    {
        _seek(this);
    }
}
