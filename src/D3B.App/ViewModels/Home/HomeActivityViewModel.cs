using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Home;

/// <summary>A card of the home page's "What do you want to do?": an activity in plain words (D675).</summary>
internal sealed partial class HomeActivityViewModel : ObservableObject
{
    private readonly Action<HomeActivityViewModel> _choose;

    /// <summary>Gets the activity's id, or <see langword="null"/> for the quests, which have a page of their own.</summary>
    public string? ActivityId { get; }

    /// <summary>Gets the key of the card's name in the app's texts, its line's key ending in Detail.</summary>
    public string Key { get; }

    /// <summary>Gets its icon and its colour (D696).</summary>
    public Look Look { get; }

    /// <summary>Gets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>Gets what it is for, in a few words.</summary>
    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    /// <summary>Gets whether it is the one being prepared.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="HomeActivityViewModel"/> class.</summary>
    /// <param name="key">The key of its name in the app's texts.</param>
    /// <param name="activityId">The activity's id, or <see langword="null"/> for a page of its own.</param>
    /// <param name="choose">Chooses it.</param>
    public HomeActivityViewModel(string key, string? activityId, Action<HomeActivityViewModel> choose)
    {
        Key = key;
        ActivityId = activityId;
        Look = Looks.OfActivity(activityId ?? QuestsModule.ActivityId);
        _choose = choose;
    }

    [RelayCommand]
    private void Choose()
    {
        _choose(this);
    }
}
