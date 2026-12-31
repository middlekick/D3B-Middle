using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using D3B.Bot.Characters;

namespace D3B.Bot.Banks;

/// <summary>What each account's bank held of each item on each server, as a bot last left it: one per host, which every bot shares (D623, D627, D747).</summary>
/// <remarks>
/// <para>
/// A fight for items counts its goals in the bags and the bank. The bank is known only while it is open: each bot tells what it
/// held as it closes, whatever opened it, and that stands for it until a bot next leaves it, what changes it through no
/// connection D3B plays unseen in between. D3B's database keeps it from one run of the host to the next, so that a run whose
/// bags alone miss a goal visits the bank once only for an account no bot left the bank of yet.
/// </para>
/// <para>
/// The bank is the account's on a server, not the character's. One kept before the servers were told apart is of server 0: it
/// stands for the bank of any, until a bot reads one of the account's.
/// </para>
/// </remarks>
public sealed class BankLedger
{
    private readonly ConcurrentDictionary<(long AccountId, int ServerId), KnownBank> _banks = new();

    /// <summary>Raised when a bot read an account's bank, with the account and the server: <see cref="TryGet"/> says what it held.</summary>
    /// <remarks>Raised on the bot's thread: a handler must not wait.</remarks>
    public event Action<long, int>? Read;

    /// <summary>Remembers what an account's bank holds, as a bot read it while open.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="serverId">The server.</param>
    /// <param name="storage">The bank, open.</param>
    /// <param name="at">When, by the bot's clock.</param>
    public void Seen(long accountId, int serverId, OpenStorage storage, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(storage);

        var items = new Dictionary<int, long>();
        var souls = new Dictionary<int, long>();

        foreach (var stack in storage.Stacks.Values)
        {
            items[stack.ItemId] = items.GetValueOrDefault(stack.ItemId) + stack.Quantity;

            foreach (var monster in stack.Souls)
                souls[monster] = souls.GetValueOrDefault(monster) + stack.Quantity;
        }

        _banks[(accountId, serverId)] = new KnownBank(items.ToFrozenDictionary(), at) { Souls = souls.ToFrozenDictionary() };

        if (serverId is not 0)
            _banks.TryRemove((accountId, 0), out _);

        Read?.Invoke(accountId, serverId);
    }

    /// <summary>Takes back what an account's bank held, such as what the database kept, without raising <see cref="Read"/>, unless a bot read it since.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="items">How many of each item it held.</param>
    /// <param name="at">When a bot read it.</param>
    /// <param name="souls">How many souls of each monster its filled soul stones held; none when not given (D709).</param>
    /// <param name="serverId">The server, or 0 when it is not known.</param>
    public void Remember(long accountId, IReadOnlyDictionary<int, long> items, DateTimeOffset at, IReadOnlyDictionary<int, long>? souls = null, int serverId = 0)
    {
        ArgumentNullException.ThrowIfNull(items);

        _banks.TryAdd((accountId, serverId), new KnownBank(items.ToFrozenDictionary(), at) { Souls = souls?.ToFrozenDictionary() ?? FrozenDictionary<int, long>.Empty });
    }

    /// <summary>Finds what an account's bank held when last read.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="serverId">The server.</param>
    /// <param name="bank">What it held, when a bot read it.</param>
    /// <returns>Whether a bot of the host, in this run or an earlier one, read it.</returns>
    public bool TryGet(long accountId, int serverId, [NotNullWhen(true)] out KnownBank? bank)
    {
        return _banks.TryGetValue((accountId, serverId), out bank) || _banks.TryGetValue((accountId, 0), out bank);
    }
}
