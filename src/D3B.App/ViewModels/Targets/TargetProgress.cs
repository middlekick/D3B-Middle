using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Studio.Targets;

namespace D3B.App.ViewModels.Targets;

/// <summary>How far a character is from a result (D824).</summary>
internal static class TargetProgress
{
    /// <summary>Gets what the character has of it.</summary>
    /// <param name="target">The result.</param>
    /// <param name="state">The character, or <see langword="null"/> while it is not connected.</param>
    /// <param name="bank">Its bank as last read, or <see langword="null"/>.</param>
    /// <returns>The amount: a stock is what the bank holds alone.</returns>
    public static long Of(Target target, CharacterState? state, KnownBank? bank)
    {
        var banked = bank?.Items.GetValueOrDefault(target.ThingId) ?? 0;

        return target.Kind switch
        {
            TargetKind.Stock => banked,
            TargetKind.Item => Bags(target.ThingId, state) + banked,
            TargetKind.Kamas => state?.Kamas ?? 0,
            TargetKind.Level => state?.Level ?? 0,
            _ => state?.Jobs.GetValueOrDefault(target.ThingId)?.Level ?? 0,
        };
    }

    /// <summary>Gets how many of an item the bags hold, what is worn aside.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="state">The character, or <see langword="null"/>.</param>
    /// <returns>The count.</returns>
    public static long Bags(int itemId, CharacterState? state)
    {
        return state?.Inventory.Values.Where(stack => stack.ItemId == itemId && !stack.IsWorn).Sum(stack => (long)stack.Quantity) ?? 0;
    }
}
