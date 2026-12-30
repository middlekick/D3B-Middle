using System.Collections.Immutable;

namespace D3B.Bot.Activities;

/// <summary>What an activity brought so far, in figures D3B keeps from one run to the next (D146).</summary>
/// <remarks>Any activity may give them: the harvest's are the items it gathered, its banks and the fights that cut it. What the fights gave is the run's own (<see cref="RunFights.Items"/>, D697).</remarks>
public sealed record ActivityStatistics
{
    /// <summary>Gets the items it brought, by item, with how many.</summary>
    public ImmutableDictionary<int, long> Items { get; init; } = ImmutableDictionary<int, long>.Empty;

    /// <summary>Gets how many times it banked.</summary>
    public int Banks { get; init; }

    /// <summary>Gets the fights that cut its steps, by kind (D144).</summary>
    public ImmutableDictionary<FightKind, int> Fights { get; init; } = ImmutableDictionary<FightKind, int>.Empty;

    /// <summary>Adds up what two activities brought, a behavior's one after the other (D697).</summary>
    /// <param name="one">The figures of one, if it has any.</param>
    /// <param name="other">The other's, if it has any.</param>
    /// <returns>Their sum, or <see langword="null"/> when neither has any.</returns>
    public static ActivityStatistics? Sum(ActivityStatistics? one, ActivityStatistics? other)
    {
        if (one is null || other is null)
            return one ?? other;

        return new ActivityStatistics
        {
            Items = Sum(one.Items, other.Items),
            Banks = one.Banks + other.Banks,
            Fights = one.Fights.SetItems(other.Fights.Select(pair => KeyValuePair.Create(pair.Key, pair.Value + one.Fights.GetValueOrDefault(pair.Key)))),
        };
    }

    /// <summary>Adds up items, by item.</summary>
    /// <param name="one">Items, with how many.</param>
    /// <param name="other">Others, with how many.</param>
    /// <returns>Every item of both, with how many in all.</returns>
    public static ImmutableDictionary<int, long> Sum(ImmutableDictionary<int, long> one, ImmutableDictionary<int, long> other)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(other);

        return one.SetItems(other.Select(pair => KeyValuePair.Create(pair.Key, pair.Value + one.GetValueOrDefault(pair.Key))));
    }
}
