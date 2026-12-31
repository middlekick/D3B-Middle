using System.Collections.Concurrent;
using D3B.Bot.Characters;

namespace D3B.Bot.Ledgers;

/// <summary>What moved the characters' kamas, and what each purse held last, which the storage keeps (D741).</summary>
public sealed class KamasBook
{
    private readonly ConcurrentDictionary<CharacterKey, long> _purses = new();

    /// <summary>Raised for each operation, from the thread that read it.</summary>
    public event Action<KamasOperation>? Noted;

    /// <summary>Gets what a character's purse held when last seen, or <see langword="null"/> when it never was.</summary>
    /// <param name="character">The character.</param>
    /// <returns>The kamas.</returns>
    public long? PurseOf(CharacterKey character)
    {
        return _purses.TryGetValue(character, out var kamas) ? kamas : null;
    }

    /// <summary>Takes back what a purse held, kept from an earlier run of D3B.</summary>
    /// <param name="character">The character.</param>
    /// <param name="kamas">The kamas.</param>
    public void Remember(CharacterKey character, long kamas)
    {
        _purses[character] = kamas;
    }

    /// <summary>Notes an operation.</summary>
    /// <param name="operation">The operation.</param>
    public void Note(KamasOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (operation.Purse is { } purse)
            _purses[operation.Character] = purse;

        Noted?.Invoke(operation);
    }
}
