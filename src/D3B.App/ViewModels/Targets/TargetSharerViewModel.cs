using CommunityToolkit.Mvvm.ComponentModel;

namespace D3B.App.ViewModels.Targets;

/// <summary>A character a result may be shared with (D827).</summary>
internal sealed partial class TargetSharerViewModel : ObservableObject
{
    /// <summary>Gets the character.</summary>
    public BotViewModel Bot { get; }

    /// <summary>Gets its name.</summary>
    public string Name => Bot.Name;

    /// <summary>Gets or sets whether it takes a part.</summary>
    [ObservableProperty]
    public partial bool IsIn { get; set; }

    /// <summary>Initializes a new instance of the <see cref="TargetSharerViewModel"/> class.</summary>
    /// <param name="bot">The character.</param>
    public TargetSharerViewModel(BotViewModel bot)
    {
        Bot = bot;
    }
}
