using System.Collections.Concurrent;

namespace D3B.Bot.Breeding;

/// <summary>What each account's stable and paddocks held when last read, whoever opened them (D723). One per host.</summary>
/// <remarks>As the banks' ledger: what changes them through no connection D3B plays is unseen until they are next opened.</remarks>
public sealed class BreedingBook
{
    private readonly ConcurrentDictionary<long, Stable> _stables = new();

    /// <summary>Raised when an account's mounts were read. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<long>? Changed;

    /// <summary>Finds an account's mounts.</summary>
    /// <param name="accountId">The account.</param>
    /// <returns>Them, as last read, or <see langword="null"/> when they never were.</returns>
    public Stable? Of(long accountId)
    {
        return _stables.GetValueOrDefault(accountId);
    }

    /// <summary>Notes what was read of an account's mounts.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="serverId">The game server: what another one held is forgotten.</param>
    /// <param name="change">Gives what is known now from what was known.</param>
    public void Note(long accountId, int serverId, Func<Stable, Stable> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        _stables.AddOrUpdate(accountId, _ => change(Stable.Empty(serverId)), (_, known) => change(known.ServerId == serverId ? known : Stable.Empty(serverId)));
        Changed?.Invoke(accountId);
    }

    /// <summary>Takes back an account's mounts, such as what the database kept, without raising <see cref="Changed"/>, unless they were read since.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="stable">What they were.</param>
    public void Remember(long accountId, Stable stable)
    {
        _stables.TryAdd(accountId, stable);
    }
}
