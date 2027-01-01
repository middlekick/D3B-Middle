using D3B.Bot.Crafting;

namespace D3B.App.ViewModels.Jobs;

/// <summary>What a craft takes, by one strategy (D787, D788).</summary>
/// <param name="Plan">The way.</param>
/// <param name="ToPay">The kamas to pay, those of the items without a price left out.</param>
/// <param name="Kept">What is not paid for is worth: held, harvested or fought for, it could be sold.</param>
/// <param name="Unpriced">What is to buy and has no known price.</param>
/// <param name="Time">How long the harvests and the fights take by the sessions; <see langword="null"/> when one was never measured.</param>
internal sealed record CraftReckoning(CraftPlan Plan, long ToPay, long Kept, IReadOnlyList<int> Unpriced, TimeSpan? Time)
{
    /// <summary>Gets what the craft really costs: what is held has its price too.</summary>
    public long Cost => ToPay + Kept;
}
