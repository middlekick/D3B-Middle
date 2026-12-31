using Avalonia.Media;

namespace D3B.App.ViewModels.Stocks;

/// <summary>An item owned, wherever it is (D747).</summary>
/// <param name="Icon">Its icon, if the pack has one.</param>
/// <param name="Name">Its name, in the app's language.</param>
/// <param name="Places">How many each place holds, and when it was last seen if not today.</param>
/// <param name="Count">How many in all, said.</param>
/// <param name="Worth">What they are worth, and the price of one.</param>
/// <param name="HeldBack">What the owner's rules hold back of it and what is free; empty when none names it (D750).</param>
/// <param name="Rule">What makes a rule on it, if the database is there.</param>
internal sealed record WealthItemViewModel(IImage? Icon, string Name, string Places, string Count, string Worth, string HeldBack, Lazy<StockRuleEditorViewModel>? Rule)
{
    /// <summary>Gets what makes a rule on it, made as it is first opened.</summary>
    public StockRuleEditorViewModel? Editor => Rule?.Value;

    /// <summary>Gets whether a rule can be made: the database is there.</summary>
    public bool CanRule => Rule is not null;

    /// <summary>Gets whether the item has its icon, else a neutral square stands in its place.</summary>
    public bool HasIcon => Icon is not null;
}
