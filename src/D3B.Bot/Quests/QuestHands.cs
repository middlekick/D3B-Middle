using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Data.Quests;

namespace D3B.Bot.Quests;

/// <summary>The steps left to the player, whichever run met them, until they are done (D811). One per host.</summary>
/// <remarks>Read and written from any thread. The storage keeps it from one run to the next.</remarks>
public sealed class QuestHands
{
    private readonly Lock _lock = new();
    private ImmutableDictionary<(CharacterKey Character, int QuestId, int ObjectiveId), QuestHand> _all = ImmutableDictionary<(CharacterKey, int, int), QuestHand>.Empty;

    /// <summary>Gets them; the same collection as long as none changes.</summary>
    public IReadOnlyDictionary<(CharacterKey Character, int QuestId, int ObjectiveId), QuestHand> All => Volatile.Read(ref _all);

    /// <summary>Raised when one is left, or done. Raised on the character's thread: a handler must not wait.</summary>
    public event Action<QuestHand>? Changed;

    /// <summary>Leaves a step to the player. One that waits already keeps its date, and says the last thing that stopped it.</summary>
    /// <param name="hand">The step.</param>
    public void Leave(QuestHand hand)
    {
        ArgumentNullException.ThrowIfNull(hand);

        var key = (hand.Character, hand.QuestId, hand.ObjectiveId);

        lock (_lock)
        {
            if (_all.TryGetValue(key, out var known) && known.IsOpen)
            {
                if (IsSame(known.Reason, hand.Reason))
                    return;

                hand = hand with { At = known.At };
            }

            Volatile.Write(ref _all, _all.SetItem(key, hand));
        }

        Changed?.Invoke(hand);
    }

    /// <summary>Says the steps a character's quest waited for are done.</summary>
    /// <param name="character">The character.</param>
    /// <param name="questId">The quest.</param>
    /// <param name="now">When.</param>
    /// <param name="isDone">Which of them, by their objective; <see langword="null"/> for all.</param>
    public void Done(CharacterKey character, int questId, DateTimeOffset now, Func<int, bool>? isDone = null)
    {
        List<QuestHand> done;

        lock (_lock)
        {
            done = [.. _all.Values.Where(hand => hand.IsOpen && hand.Character == character && hand.QuestId == questId && isDone?.Invoke(hand.ObjectiveId) is not false).Select(hand => hand with { DoneAt = now })];

            if (done.Count is 0)
                return;

            Volatile.Write(ref _all, _all.SetItems(done.Select(hand => KeyValuePair.Create((hand.Character, hand.QuestId, hand.ObjectiveId), hand))));
        }

        foreach (var hand in done)
            Changed?.Invoke(hand);
    }

    /// <summary>Closes the steps the server's word shows done, whoever did them.</summary>
    /// <param name="state">The character.</param>
    /// <param name="quests">The game's quests.</param>
    /// <param name="now">When.</param>
    public void Follow(CharacterState state, QuestCatalog quests, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(quests);

        foreach (var questId in All.Values.Where(hand => hand.IsOpen && hand.Character == state.Key).Select(hand => hand.QuestId).Distinct().ToList())
        {
            if (state.Quests.TryGetValue(questId, out var progress))
                Done(state.Key, questId, now, objective => objective is 0 || (!progress.Objectives.IsEmpty && !progress.Objectives.Contains(objective)));
            else if (state.FinishedQuests.Contains(questId) && !(quests.TryGetQuest(questId, out var quest) && quest.Repeats))
                Done(state.Key, questId, now);
        }
    }

    /// <summary>Takes back steps, such as those the database kept, telling nobody.</summary>
    /// <param name="hands">Them.</param>
    public void Remember(IEnumerable<QuestHand> hands)
    {
        lock (_lock)
            Volatile.Write(ref _all, _all.SetItems(hands.Select(hand => KeyValuePair.Create((hand.Character, hand.QuestId, hand.ObjectiveId), hand))));
    }

    private static bool IsSame(GameText one, GameText other)
    {
        return one.Format.In(System.Globalization.CultureInfo.InvariantCulture) == other.Format.In(System.Globalization.CultureInfo.InvariantCulture) && one.Values.SequenceEqual(other.Values);
    }
}
