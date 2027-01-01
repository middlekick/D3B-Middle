using D3B.Bot.Localization;

namespace D3B.Bot.Activities;

/// <summary>Something an activity uses up, and how much of it the character carries (D777).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Count">How many are carried, those worn included.</param>
/// <param name="PerUse">How many one use takes.</param>
/// <param name="Least">The uses left from which it is running out.</param>
public sealed record Supply(int ItemId, long Count, int PerUse = 1, int Least = 1)
{
    /// <summary>Gets how many uses are left.</summary>
    public long Uses => Count / Math.Max(1, PerUse);

    /// <summary>Gets how many are left, in words.</summary>
    public GameText Said => GameText.Of(ActivityTexts.Text("SupplyLow"), GameTextValue.Item(ItemId), GameTextValue.Number(Count));

    /// <summary>Gets whether it is running out.</summary>
    public bool IsLow => Uses <= Least;
}
