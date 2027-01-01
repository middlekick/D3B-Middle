using System.Collections.Immutable;
using System.Text.Json.Nodes;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Crafting;
using D3B.Bot.Fighting;
using D3B.Bot.Harvesting;
using D3B.Bot.Settings;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using D3B.Studio.Behaviors.Nodes;

namespace D3B.Studio.Targets;

/// <summary>Turns a result asked for into a list of steps, as the owner's lists are (D824): what brings it, until it is there, then the bank for a stock.</summary>
/// <remarks>Nothing is written: a result taken up again is reckoned from what the character has by then.</remarks>
public static class TargetSteps
{
    /// <summary>The condition on what the bags and the bank hold.</summary>
    public const string Owned = "owned.atLeast";

    /// <summary>The step that puts items in the bank.</summary>
    public const string Bank = "bank.items";

    /// <summary>Makes the list a result is played with.</summary>
    /// <param name="target">The result.</param>
    /// <param name="name">What the list, and so the session, is called.</param>
    /// <param name="left">How many of its item are still to be had.</param>
    /// <param name="activities">The activities' definitions.</param>
    /// <returns>The list, kept nowhere.</returns>
    public static BehaviorAsset Of(Target target, string name, int left, ActivityCatalog activities)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(activities);

        return Written(target.Id, name, [.. Steps(target, left, activities)]);
    }

    /// <summary>Makes the list several results are played with, one after the other (D829). One that fails stops what follows it.</summary>
    /// <param name="id">The set's id.</param>
    /// <param name="name">What the list, and so the session, is called.</param>
    /// <param name="targets">The results, each with how many of its item are still to be had.</param>
    /// <param name="activities">The activities' definitions.</param>
    /// <returns>The list, kept nowhere.</returns>
    public static BehaviorAsset Of(string id, string name, IEnumerable<(Target Target, int Left)> targets, ActivityCatalog activities)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(activities);

        return Written(id, name, [.. targets.SelectMany(each => Steps(each.Target, each.Left, activities))]);
    }

    private static BehaviorAsset Written(string id, string name, ImmutableArray<NodeCall> steps)
    {
        return BehaviorSequences.Write(new BehaviorAsset { Id = "target-" + id, Name = name }, new BehaviorSequence(steps, StepRepeat.Once));
    }

    private static IEnumerable<NodeCall> Steps(Target target, int left, ActivityCatalog activities)
    {
        // What buys is played once: played again, it would have its whole budget again. It knows by itself when it has enough.
        if (!target.IsItem || left > 0)
            yield return Bring(target, left, activities) with { Repeat = target.Way is TargetWay.Buy or TargetWay.Craft ? StepRepeat.Once : StepRepeat.Until(Goal(target)) };

        if (target.Kind is TargetKind.Stock)
            yield return new NodeCall(Bank, Values((nameof(ItemsValues.Items), new JsonArray(target.ThingId))));
    }

    private static NodeCall Goal(Target target)
    {
        return target.Kind switch
        {
            TargetKind.Kamas => new NodeCall("kamas.atLeast", Values((nameof(AmountValues.Amount), target.Amount))),
            TargetKind.Level => new NodeCall("level.atLeast", Values((nameof(LevelValues.Level), target.Amount))),
            TargetKind.Job => new NodeCall("job.levelAtLeast", Values((nameof(LevelValues.Job), target.ThingId), (nameof(LevelValues.Level), target.Amount))),
            _ => new NodeCall(Owned, Values((nameof(AmountValues.Items), new JsonArray(target.ThingId)), (nameof(AmountValues.Amount), target.Amount))),
        };
    }

    private static NodeCall Bring(Target target, int left, ActivityCatalog activities)
    {
        ItemAmount[] lacking = [new(target.ThingId, Math.Min(left, Math.Min(AuctionsModule.MostBought, CraftingModule.MostCrafted)))];

        return target.Way switch
        {
            TargetWay.Profile => new NodeCall(BehaviorSequences.PlayProfile, Values((nameof(ProfileStepValues.Profile), target.Profile), (nameof(ProfileStepValues.Minutes), ProfileStepValues.MostMinutes))),
            TargetWay.Harvest => Activity(HarvestingModule.ActivityId, target.IsItem ? new HarvestSettings { Mode = HarvestMode.List, Resources = [target.ThingId], Place = HarvestPlace.Automatic } : new HarvestSettings { Mode = HarvestMode.ByProfession, Jobs = [target.ThingId], Place = HarvestPlace.Automatic }),
            TargetWay.Craft => Activity(CraftingModule.ActivityId, new CraftSettings { Items = lacking, Pace = target.Pace, Fight = true, AllowPurchases = target.Budget > 0, Budget = target.Budget }),
            TargetWay.Buy => Activity(AuctionsModule.BuyActivityId, new BuySettings { Items = lacking, AllowPurchases = target.Budget > 0, Budget = target.Budget }),
            _ => Activity(FightingModule.ActivityId, target.IsItem ? new FightSettings { Mode = FightMode.Items, Goals = [new ItemAmount(target.ThingId, target.Amount)] } : new FightSettings()),
        };

        NodeCall Activity(string id, object settings)
        {
            var definition = activities.All.First(activity => activity.Id == id);

            return new NodeCall(id, JsonNode.Parse(definition.Settings.Write(settings))!.AsObject().ToImmutableSortedDictionary(value => value.Key, value => value.Value?.DeepClone()));
        }
    }

    private static ImmutableSortedDictionary<string, JsonNode?> Values(params (string Key, JsonNode? Value)[] values)
    {
        return values.ToImmutableSortedDictionary(value => value.Key, value => value.Value);
    }
}
