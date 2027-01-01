using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>Says what to do next to have a mount, from the plan and from what the stable and the paddocks held when last read (D724).</summary>
public static class BreedingAdvisor
{
    // Both gauges rise there: the stamina below 0, the maturity down to it.
    private const int LeastSerenity = -MountCatalog.MaturityReach;

    /// <summary>Lists what to do, what can be done now first, then by hour.</summary>
    /// <param name="plan">The way to the mount.</param>
    /// <param name="stable">The mounts, or <see langword="null"/> when they were never read.</param>
    /// <param name="catalog">The mounts of the game.</param>
    /// <param name="options">What the plan counts on.</param>
    /// <returns>The tasks, none once the mount is owned.</returns>
    public static IReadOnlyList<BreedingTask> Tasks(BreedingPlan plan, Stable? stable, MountCatalog catalog, BreedingOptions options)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(options);

        if (plan.IsDone)
            return [];

        var tasks = new List<BreedingTask>();
        var unread = stable?.Paddocks.Where(paddock => paddock.Value.At is null && paddock.Value.Count > 0).Select(paddock => paddock.Key).ToArray() ?? [];

        if (stable is null)
            tasks.Add(new BreedingTask(BreedingTaskKind.Read, []));

        tasks.AddRange(unread.Select(paddock => new BreedingTask(BreedingTaskKind.Read, [], paddock)));

        var free = (stable?.Mounts.Values ?? []).Where(mount => plan.Steps.Any(step => step.Uses > 0 && step.Mount.ItemId == mount.ItemId)).OrderByDescending(mount => mount.Level).ThenBy(mount => mount.Id, StringComparer.Ordinal).ToList();

        var packed = free.Where(mount => mount.IsPacked && (mount.IsFertile || (options.Clones && !mount.IsSenile))).ToArray();

        free.RemoveAll(mount => mount.IsPacked);

        var unmated = new List<(MountPair Pair, long Left)>();

        // The highest first: what it gives is nearest the mount wanted.
        foreach (var step in plan.Steps.Reverse().Where(step => step.Matings > 0))
        {
            var left = step.Matings;

            for (; left > 0 && Couple(free.Where(mount => mount.IsReady), step.Pair!.Value) is var (male, female); left--)
            {
                tasks.Add(new BreedingTask(BreedingTaskKind.Mate, [male, female], ItemId: step.Mount.ItemId));
                free.Remove(male);
                free.Remove(female);
            }

            unmated.Add((step.Pair!.Value, left));
        }

        if (options.Clones)
        {
            foreach (var step in plan.Steps.Where(step => step.Uses > 0))
            {
                var bred = free.Where(mount => mount.ItemId == step.Mount.ItemId && mount.IsSterile && !mount.IsSenile).ToArray();

                for (var i = 0; i + 1 < bred.Length; i += 2)
                    tasks.Add(new BreedingTask(BreedingTaskKind.Clone, [bred[i], bred[i + 1]], ItemId: step.Mount.ItemId));
            }
        }

        var speed = catalog.Tiers.Span[Math.Clamp(options.Tier, 0, catalog.Tiers.Length - 1)].Points / BreedingPlanner.Beat.TotalSeconds;

        foreach (var paddock in free.Where(mount => mount.IsFertile && !mount.IsReady && mount.Paddock is not Stable.Place).GroupBy(mount => mount.Paddock).OrderBy(group => group.Key))
        {
            if (stable!.Paddocks.GetValueOrDefault(paddock.Key) is not { At: { } at } reading)
                continue;

            // One paddock, one pace: what most of its mounts need.
            var most = paddock.GroupBy(Need).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First();
            var gauges = GaugesOf(most.Key);
            var isSet = gauges.All(reading.Active.Contains) && reading.Active.All(gauge => gauges.Contains(gauge) || gauge is PaddockGauge.Feeder);

            tasks.Add(isSet
                ? new BreedingTask(BreedingTaskKind.Wait, [.. most], paddock.Key, gauges, At: at.AddSeconds(most.Max(mount => Left(mount, most.Key)) / speed))
                : new BreedingTask(BreedingTaskKind.Set, [.. most], paddock.Key, gauges));
        }

        if (packed.Length > 0)
            tasks.Add(new BreedingTask(BreedingTaskKind.Unpack, packed));

        // A paddock holds ten and has one pace: those that need the same gauges go together.
        foreach (var group in Raised(free, unmated).Where(mount => !mount.IsReady && mount.Paddock is Stable.Place).GroupBy(Need).OrderByDescending(group => group.Count()).ThenBy(group => group.Key))
            tasks.AddRange(group.Chunk(BreedingPlanner.PaddockRoom).Select(mounts => new BreedingTask(BreedingTaskKind.Place, mounts, Gauges: GaugesOf(group.Key))));

        tasks.AddRange(plan.Steps.Where(step => step.Lacking > 0 && step.Source is not BreedingSource.Birth).Select(step => new BreedingTask(step.Source is BreedingSource.Capture ? BreedingTaskKind.Capture : BreedingTaskKind.Purchase, [], ItemId: step.Mount.ItemId, Count: step.Lacking)));

        // Stable: what can be done now keeps its order.
        return [.. tasks.OrderBy(task => task.At ?? DateTimeOffset.MinValue)];
    }

    // Those the matings left ask for, the most advanced first: a couple for each, else the half that is owned.
    private static List<OwnedMount> Raised(IEnumerable<OwnedMount> free, IEnumerable<(MountPair Pair, long Left)> unmated)
    {
        var fertile = free.Where(mount => mount.IsFertile).OrderByDescending(mount => (long)mount.Love + mount.Maturity + mount.Stamina).ToList();
        var raised = new List<OwnedMount>();

        foreach (var (pair, matings) in unmated)
        {
            for (var left = matings; left > 0; left--)
            {
                OwnedMount?[] chosen = Couple(fertile, pair) is var (male, female) ? [male, female] : [fertile.Find(mount => mount.ItemId == pair.First) ?? fertile.Find(mount => mount.ItemId == pair.Second)];

                if (chosen[0] is null)
                    break;

                foreach (var mount in chosen.OfType<OwnedMount>())
                {
                    fertile.Remove(mount);
                    raised.Add(mount);
                }
            }
        }

        return raised;
    }

    private static (OwnedMount Male, OwnedMount Female)? Couple(IEnumerable<OwnedMount> free, MountPair pair)
    {
        var mounts = free.ToArray();

        foreach (var (first, second) in new[] { (pair.First, pair.Second), (pair.Second, pair.First) })
        {
            if (Array.Find(mounts, mount => mount.IsMale && mount.ItemId == first) is { } male && Array.Find(mounts, mount => !mount.IsMale && mount.ItemId == second) is { } female)
                return (male, female);
        }

        return null;
    }

    private static Phase Need(OwnedMount mount)
    {
        if (mount.IsGrown)
            return mount.Serenity >= MountCatalog.Calm ? Phase.Love : Phase.Calm;

        return mount.Serenity >= MountCatalog.Calm ? Phase.Upset : mount.Serenity < LeastSerenity ? Phase.Calm : Phase.Growth;
    }

    private static IReadOnlyList<PaddockGauge> GaugesOf(Phase phase)
    {
        return phase switch
        {
            Phase.Upset => [PaddockGauge.Slapper],
            Phase.Calm => [PaddockGauge.Patter],
            Phase.Growth => [PaddockGauge.Blaster, PaddockGauge.Trough],
            _ => [PaddockGauge.DragoButt],
        };
    }

    // The points its longest gauge lacks before something else is to be done.
    private static double Left(OwnedMount mount, Phase phase)
    {
        return phase switch
        {
            Phase.Upset => mount.Serenity - MountCatalog.Calm + 1,
            Phase.Calm => (mount.IsGrown ? MountCatalog.Calm : LeastSerenity) - mount.Serenity,
            Phase.Growth => MountCatalog.FullGauge - Math.Min(mount.Stamina, mount.Maturity),
            _ => MountCatalog.FullGauge - mount.Love,
        };
    }

    // In the order a mount goes through them.
    private enum Phase
    {
        Upset,
        Calm,
        Growth,
        Love,
    }
}
