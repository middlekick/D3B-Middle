using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Crafting;

namespace D3B.App.ViewModels.Jobs;

/// <summary>A strategy for a craft's ingredients (D788).</summary>
internal sealed partial class StrategyViewModel
{
    private readonly Action<CraftPace> _choose;

    /// <summary>Gets the strategy.</summary>
    public CraftPace Pace { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets the kamas to pay.</summary>
    public string ToPay { get; }

    /// <summary>Gets what it really costs, what is held counted at its price.</summary>
    public string Cost { get; }

    /// <summary>Gets what is gathered, and for how long.</summary>
    public string Gathers { get; }

    /// <summary>Gets whether its tree shows.</summary>
    public bool IsChosen { get; }

    /// <summary>Initializes a new instance of the <see cref="StrategyViewModel"/> class.</summary>
    /// <param name="pace">The strategy.</param>
    /// <param name="name">Its name.</param>
    /// <param name="toPay">The kamas to pay.</param>
    /// <param name="cost">What it really costs.</param>
    /// <param name="gathers">What is gathered.</param>
    /// <param name="isChosen">Whether its tree shows.</param>
    /// <param name="choose">Shows its tree.</param>
    public StrategyViewModel(CraftPace pace, string name, string toPay, string cost, string gathers, bool isChosen, Action<CraftPace> choose)
    {
        Pace = pace;
        Name = name;
        ToPay = toPay;
        Cost = cost;
        Gathers = gathers;
        IsChosen = isChosen;
        _choose = choose;
    }

    [RelayCommand]
    private void Choose()
    {
        _choose(Pace);
    }
}
