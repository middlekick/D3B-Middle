using D3B.App.ViewModels.Jobs;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Prices;
using D3B.Bot.Quests;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Storage.Runs;
using D3B.Studio.Targets;

namespace D3B.App.ViewModels.Targets;

/// <summary>Finds the ways to have a result, the best first, each with its time as a range (D825).</summary>
internal sealed class TargetReckoner
{
    /// <summary>The most ways shown: the best, and others to compare it with.</summary>
    public const int MostOffers = 3;

    // Under it, a session says little of an hour's play.
    private static readonly TimeSpan _shortest = TimeSpan.FromMinutes(10);

    private readonly GameTables _tables;
    private readonly CraftReckoner _crafts;
    private readonly FarmEstimator? _estimator;
    private readonly IReadOnlyDictionary<int, long> _prices;
    private readonly Func<int, CraftSource, bool> _gives;
    private readonly IReadOnlyList<RunRecord> _runs;
    private readonly IReadOnlyList<(string Id, string Name)> _profiles;
    private readonly QuestTimes _times;

    /// <summary>Initializes a new instance of the <see cref="TargetReckoner"/> class.</summary>
    /// <param name="tables">The game's tables.</param>
    /// <param name="crafts">What reckons a craft.</param>
    /// <param name="estimator">What knows which monster drops an item, when the pack holds the maps.</param>
    /// <param name="prices">The server's last prices.</param>
    /// <param name="gives">Tells whether an item may be harvested or fought for.</param>
    /// <param name="runs">The character's sessions.</param>
    /// <param name="profiles">The owner's profiles.</param>
    /// <param name="times">How long a fight takes.</param>
    public TargetReckoner(GameTables tables, CraftReckoner crafts, FarmEstimator? estimator, IReadOnlyDictionary<int, long> prices, Func<int, CraftSource, bool> gives, IReadOnlyList<RunRecord> runs, IReadOnlyList<(string Id, string Name)> profiles, QuestTimes times)
    {
        _tables = tables;
        _crafts = crafts;
        _estimator = estimator;
        _prices = prices;
        _gives = gives;
        _runs = [.. runs.Where(run => run.StoppedAt - run.StartedAt >= _shortest)];
        _profiles = profiles;
        _times = times;
    }

    /// <summary>Finds the ways.</summary>
    /// <param name="target">The result.</param>
    /// <param name="state">The character.</param>
    /// <param name="left">How many of its item are still to be had.</param>
    /// <returns>The ways, the one advised first; none for a result nothing brings.</returns>
    public IReadOnlyList<TargetOffer> OffersFor(Target target, CharacterState state, long left)
    {
        var offers = target.IsItem ? OfItem(target.ThingId, Math.Max(1, left)) : OfProfiles(target, state);

        // What costs nothing first, then the shortest; a time nothing tells and a price unknown come last, and so does buying.
        var ordered = offers.OrderBy(offer => offer.Way is TargetWay.Buy).ThenBy(offer => offer.IsCostPartial).ThenBy(offer => offer.Cost).ThenBy(offer => offer.Speed ?? TimeSpan.MaxValue).ToList();

        if (ordered.Count is 0)
            return [];

        var timed = ordered.Where(offer => offer is { Speed: not null, IsCostPartial: false }).ToList();
        var fastest = timed.MinBy(offer => offer.Speed);
        var balanced = timed.Count > 2 ? timed.MinBy(offer => Share(offer.Cost, timed.Max(other => other.Cost)) + Share(offer.Speed!.Value.Ticks, timed.Max(other => other.Speed!.Value.Ticks))) : null;
        var cheapest = ordered.OrderBy(offer => offer.IsCostPartial).ThenBy(offer => offer.Cost).First();
        var best = ordered.Select(offer => offer with
        {
            Strategies = (offer == cheapest ? TargetStrategies.Cheapest : 0) | (offer == fastest ? TargetStrategies.Fastest : 0) | (offer == balanced ? TargetStrategies.Balanced : 0),
        }).ToList();

        // The same way may be the best at several things: it is said once. Buying is always offered, whatever else is.
        var shown = best.OrderByDescending(offer => offer.Strategies is not TargetStrategies.None).ThenByDescending(offer => offer.Way is TargetWay.Buy).Take(MostOffers).ToList();

        return [.. best.Where(shown.Contains)];
    }

    private static double Share(long part, long most)
    {
        return most > 0 ? (double)part / most : 0;
    }

    // The mean of the sessions between the best and the worst of them: one alone says only about half to twice.
    private static (QuestSpan Time, ZoneTrust Trust)? Measured(double left, IReadOnlyList<(TimeSpan Played, double Gained)> sessions)
    {
        var telling = sessions.Where(session => session.Gained > 0).ToList();

        if (telling.Count is 0)
            return null;

        var played = TimeSpan.FromTicks(telling.Sum(session => session.Played.Ticks));
        var usual = left / (telling.Sum(session => session.Gained) / played.TotalHours);
        var rates = telling.Select(session => session.Gained / session.Played.TotalHours).ToList();
        var (least, most) = telling.Count is 1 ? (usual / 2, usual * 2) : (left / rates.Max(), left / rates.Min());

        return (new QuestSpan(Hours(least), Hours(usual), Hours(most)), ZoneFigures.TrustOf(played, telling));
    }

    private static TimeSpan Hours(double hours)
    {
        return TimeSpan.FromHours(Math.Min(hours, 100_000));
    }

    private List<TargetOffer> OfItem(int itemId, long left)
    {
        var offers = new List<TargetOffer>();
        var brought = _runs.Select(run => (IsHunt: run.FightsWon > run.Protectors + run.Aggressions, Session: (run.StoppedAt - run.StartedAt, (double)run.Items.GetValueOrDefault(itemId)))).ToList();

        if (_gives(itemId, CraftSource.Harvest))
            offers.Add(Timed(TargetWay.Harvest, Measured(left, [.. brought.Where(run => !run.IsHunt).Select(run => run.Session)]), GatherTime.OfHarvest(left)));

        if (_gives(itemId, CraftSource.Fight))
            offers.Add(Timed(TargetWay.Fight, Measured(left, [.. brought.Where(run => run.IsHunt).Select(run => run.Session)]), GatherTime.OfFights(_estimator, itemId, left, _times)));

        if (_crafts.MayCraft(itemId))
            offers.AddRange(Enum.GetValues<CraftPace>().Select(pace => CraftOf(itemId, left, pace)).OfType<TargetOffer>().DistinctBy(offer => (offer.Cost, offer.Time, offer.IsCostPartial)));

        if (_prices.GetValueOrDefault(itemId) is > 0 and var price)
            offers.Add(new TargetOffer(TargetWay.Buy) { Cost = price * left, Buys = true });

        return offers;
    }

    private TargetOffer? CraftOf(int itemId, long left, CraftPace pace)
    {
        if (_crafts.Reckon(itemId, (int)Math.Min(left, CraftingModule.MostCrafted), pace) is not { } craft)
            return null;

        // The plan's time leaves out the way to the auction house, where its ingredients are bought.
        var buys = craft.Plan.Needs.Any(need => need.Source is CraftSource.Buy);
        var time = TimeOf(craft.Plan);

        return new TargetOffer(TargetWay.Craft, buys && time is { } span ? span + new QuestSpan(TargetOffer.Trip, TargetOffer.Trip, TargetOffer.Trip) : time)
        {
            Pace = pace,
            Cost = craft.ToPay,
            IsCostPartial = craft.Unpriced.Count > 0,
            Buys = buys,
        };
    }

    private static TargetOffer Timed(TargetWay way, (QuestSpan Time, ZoneTrust Trust)? measured, QuestSpan? reckoned)
    {
        return measured is { } known ? new TargetOffer(way, known.Time, known.Trust) : new TargetOffer(way, reckoned);
    }

    // What the ingredients take to gather; the crafts themselves are short beside it.
    private QuestSpan? TimeOf(CraftPlan plan)
    {
        var all = default(QuestSpan);

        foreach (var need in plan.Needs.Where(need => need.Source is not CraftSource.Buy))
        {
            if (GatherTime.Of(_tables, _estimator, need.ItemId, need.Amount, _times) is not { } time)
                return null;

            all += time;
        }

        return all;
    }

    // What the character played already, by what it brought an hour; then what any character of its level may try.
    private List<TargetOffer> OfProfiles(Target target, CharacterState state)
    {
        var left = target.Kind switch
        {
            TargetKind.Kamas => target.Amount - state.Kamas,
            TargetKind.Job => state.Jobs.TryGetValue(target.ThingId, out var job) ? JobLearning.FloorOf(target.Amount) - job.Experience : 0,
            _ => 0,
        };
        var offers = new List<(TargetOffer Offer, double Rate)>();

        foreach (var profile in _profiles)
        {
            var sessions = _runs.Where(run => run.Title == profile.Name).Select(run => (Played: run.StoppedAt - run.StartedAt, Gained: GainOf(run))).ToList();

            if (sessions.Count is 0 || sessions.Sum(session => session.Gained) <= 0)
                continue;

            // The game does not tell a character's experience: the level's time is said unknown, never guessed.
            var measured = left > 0 ? Measured(left, sessions) : null;

            offers.Add((new TargetOffer(TargetWay.Profile, measured?.Time, measured?.Trust) { Profile = profile }, sessions.Sum(session => session.Gained) / sessions.Sum(session => session.Played.TotalHours)));
        }

        var best = offers.OrderByDescending(offer => offer.Rate).Take(MostOffers - 1).Select(offer => offer.Offer).ToList();

        if (target.Kind is TargetKind.Level)
            best.Add(new TargetOffer(TargetWay.Fight));

        if (target.Kind is TargetKind.Job && _tables.Jobs.Skills.ToArray().Any(skill => skill.JobId == target.ThingId && skill.GatheredItemId != Skill.NoItem))
            best.Add(new TargetOffer(TargetWay.Harvest));

        return best;

        double GainOf(RunRecord run)
        {
            return target.Kind switch
            {
                TargetKind.Kamas => run.Net,
                TargetKind.Job => run.Jobs.Where(job => job.JobId == target.ThingId).Sum(job => job.Experience),
                _ => run.Experience,
            };
        }
    }
}
