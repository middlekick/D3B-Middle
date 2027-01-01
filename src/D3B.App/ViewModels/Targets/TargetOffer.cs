using D3B.App.ViewModels.Prices;
using D3B.Bot.Crafting;
using D3B.Bot.Quests;
using D3B.Studio.Targets;

namespace D3B.App.ViewModels.Targets;

/// <summary>A way to have a result, and what it takes (D825).</summary>
/// <param name="Way">What brings it.</param>
/// <param name="Time">How long, between the best and the worst; <see langword="null"/> when nothing tells.</param>
/// <param name="Trust">How far the owner's sessions bear the time out; <see langword="null"/> for a calculation alone.</param>
internal sealed record TargetOffer(TargetWay Way, QuestSpan? Time = null, ZoneTrust? Trust = null)
{
    /// <summary>The time a trip to the auction house is reckoned at.</summary>
    public static readonly TimeSpan Trip = TimeSpan.FromMinutes(10);

    /// <summary>Gets the kamas it costs at the last prices; 0 for nothing to buy.</summary>
    public long Cost { get; init; }

    /// <summary>Gets whether something it buys has no known price.</summary>
    public bool IsCostPartial { get; init; }

    /// <summary>Gets whether it buys anything, and so needs a budget.</summary>
    public bool Buys { get; init; }

    /// <summary>Gets what the ingredients of a craft are chosen for.</summary>
    public CraftPace Pace { get; init; }

    /// <summary>Gets what it is the best at, among the ways known (D826); none for another way.</summary>
    public TargetStrategies Strategies { get; init; }

    /// <summary>Gets the time the ways are compared by: a trip to the auction house is short, and a time nothing tells is none.</summary>
    public TimeSpan? Speed => Way is TargetWay.Buy ? Trip : Time?.Usual;

    /// <summary>Gets the profile it plays, its id and its name.</summary>
    public (string Id, string Name)? Profile { get; init; }

    /// <summary>Tells whether it is the way a result is set to.</summary>
    /// <param name="target">The result.</param>
    /// <returns>Whether it is.</returns>
    public bool Is(Target target)
    {
        return Way == target.Way && Profile?.Id == target.Profile && (Way is not TargetWay.Craft || Pace == target.Pace);
    }
}
