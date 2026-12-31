using System.Windows.Input;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using D3B.App.ViewModels.Characters;
using D3B.Bot.Characters;

namespace D3B.App.ViewModels.Home;

/// <summary>A character's card on the home page: its portrait with a dot of its state, its name, what it does or that it is disconnected, its profile and a button to play or pause it; a click opens its tab (D406, D514).</summary>
internal sealed partial class HomeCharacterViewModel
{
    private readonly CharactersViewModel _characters;

    /// <summary>Gets the character.</summary>
    public CharacterKey Key { get; }

    /// <summary>Gets the character's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the first letters of its name, its portrait without a head.</summary>
    public required string Initials { get; init; }

    /// <summary>Gets what it does, or that it is disconnected.</summary>
    public required string Detail { get; init; }

    /// <summary>Gets its class's head, if known and in the pack.</summary>
    public IImage? Head { get; init; }

    /// <summary>Gets its portrait's colour, its breed's.</summary>
    public required IBrush PortraitColor { get; init; }

    /// <summary>Gets the dot of its state, or <see langword="null"/> when it is not connected.</summary>
    public IBrush? StateBrush { get; init; }

    /// <summary>Gets whether the character is disconnected: its row is dimmed.</summary>
    public bool IsDimmed { get; init; }

    /// <summary>Gets whether the character is connected, so that its card offers to play it.</summary>
    public bool IsOnline => !IsDimmed;

    /// <summary>Gets the profile it plays, or that it has none; empty while it is disconnected.</summary>
    public string Profile { get; init; } = "";

    /// <summary>Gets whether it plays now: its button pauses it.</summary>
    public bool IsPlaying { get; init; }

    /// <summary>Gets whether its button may start its profile or resume it.</summary>
    public bool CanPlay { get; init; }

    /// <summary>Gets what its button does, or why it cannot.</summary>
    public string PlayTip { get; init; } = "";

    /// <summary>Gets whether it runs an activity, which its other button stops.</summary>
    public bool CanStop { get; init; }

    /// <summary>Gets how long its session has lasted and its fights, empty while it runs none (D675).</summary>
    public string Figures { get; init; } = "";

    /// <summary>Gets what its session brought in kamas, and by hour, empty when nothing says (D675).</summary>
    public string Worth { get; init; } = "";

    /// <summary>Gets why it stopped, did not start or began its activity anew, empty when all goes well (D675).</summary>
    public string Problem { get; init; } = "";

    /// <summary>Gets how far its activity is, empty when it does not say (D762).</summary>
    public string Progress { get; init; } = "";

    /// <summary>Gets how far its activity is, from 0 to 100.</summary>
    public double ProgressPercent { get; init; }

    /// <summary>Gets how full it is, and when it is to stop, empty when neither is known.</summary>
    public string More { get; init; } = "";

    /// <summary>Gets what plays its last activity again, if it can.</summary>
    public ICommand? Again { get; init; }

    /// <summary>Gets the name of its last activity, in the button that plays it again.</summary>
    public string AgainText { get; init; } = "";

    /// <summary>Gets what opens the profile it plays, or would play, if it has one.</summary>
    public ICommand? OpenProfile { get; init; }

    /// <summary>Gets what shows its last problem and what to do about it.</summary>
    public ICommand? Explain { get; init; }

    /// <summary>Gets whether its last activity can be played again.</summary>
    public bool CanAgain => Again is not null;

    /// <summary>Gets whether it has a profile to open.</summary>
    public bool CanOpenProfile => OpenProfile is not null;

    /// <summary>Gets whether something went wrong.</summary>
    public bool HasProblem => Problem.Length > 0;

    /// <summary>Gets whether a button shows under its figures.</summary>
    public bool HasCommands => CanAgain || CanOpenProfile || HasProblem;

    /// <summary>Gets whether its button does something: it plays, or play is allowed.</summary>
    public bool CanPlayOrPause => IsPlaying || CanPlay;

    /// <summary>Initializes a new instance of the <see cref="HomeCharacterViewModel"/> class.</summary>
    /// <param name="characters">The characters' panel, which chooses and opens them.</param>
    /// <param name="key">The character.</param>
    public HomeCharacterViewModel(CharactersViewModel characters, CharacterKey key)
    {
        _characters = characters;
        Key = key;
    }

    // Through the run block, which then drives this character: F5, F6 and the title row follow what the card did.
    [RelayCommand]
    private void PlayOrPause()
    {
        if (_characters.RunBlock is not { } run || !CanPlayOrPause)
            return;

        run.Drive(Key);
        run.PlayOrPause();
    }

    [RelayCommand]
    private void Stop()
    {
        if (_characters.RunBlock is not { } run)
            return;

        run.Drive(Key);
        run.Stop();
    }

    [RelayCommand]
    private void Open()
    {
        _characters.Open(Key);
    }
}
