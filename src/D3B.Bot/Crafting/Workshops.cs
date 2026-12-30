using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Crafting;

/// <summary>The professions' workshops: opening the one of the character's map, and making a recipe in it (D703).</summary>
/// <remarks>
/// Measured on the owner's five crafts, client 3.8.4.9: a workshop is an element of a skill of its own, whose use opens an
/// exchange. The recipe named, the server lists each ingredient by an event of its own, takes how many times to make it, then
/// makes it once the character says it is ready, 20 to 25 ms later, all at once: 630 loaves in one craft. The ingredients came
/// out of the bags each time.
/// </remarks>
public static class Workshops
{
    /// <summary>Finds the workshop of a skill on the character's map.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="skillId">The skill.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    public static MapElement? Find(CharacterState state, int skillId)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.Elements.Values.FirstOrDefault(element => element.TryGetEnabled(skillId, out _));
    }

    /// <summary>Opens the workshop of the character's map.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="skillId">Its skill.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended: <see cref="CraftOutcome.Done"/> once it is open.</returns>
    public static async Task<CraftOutcome> OpenWorkshopAsync(this BotContext context, int skillId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Find(context.State, skillId) is not { } element)
            return CraftOutcome.NoWorkshop;

        var opened = context.Expect((side, message, _) => side is RelayDirection.FromServer && (message is CraftStartedEvent || IsRefusal(message)));

        switch (await context.UseAsync(element.ElementId, skillId, cancellationToken).ConfigureAwait(false))
        {
            case UseOutcome.Used:
                break;
            case UseOutcome.Busy:
                return CraftOutcome.Busy;
            case UseOutcome.NoAnswer or UseOutcome.NotEnded:
                return CraftOutcome.NoAnswer;
            default:
                return CraftOutcome.Refused;
        }

        if (context.State.Workshop is null && await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is not CraftStartedEvent)
            return context.State.Workshop is null ? CraftOutcome.Refused : CraftOutcome.Done;

        // The client shows the workshop before a recipe is named.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return CraftOutcome.Done;
    }

    /// <summary>Makes a recipe in the open workshop, its ingredients in the bags.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item the recipe gives.</param>
    /// <param name="count">How many times to make it, at once.</param>
    /// <param name="ingredients">How many ingredients the recipe has.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended, and how many times the server made it, which may be fewer than asked.</returns>
    public static async Task<(CraftOutcome Outcome, int Made)> CraftAsync(this BotContext context, int itemId, int count, int ingredients, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ingredients);

        if (context.State.Workshop is null)
            return (CraftOutcome.Busy, 0);

        var added = 0;
        var filled = context.Expect((side, message, _) => side is RelayDirection.FromServer && ((message is ExchangeObjectsAddedEvent && ++added >= ingredients) || IsRefusal(message)));

        await context.SendAsync(new CraftRecipeRequest { ItemId = itemId }, cancellationToken).ConfigureAwait(false);

        switch (await filled.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false))
        {
            case null:
                return (CraftOutcome.NoAnswer, 0);
            case not ExchangeObjectsAddedEvent:
                return (CraftOutcome.Refused, 0);
        }

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        if (count > 1)
        {
            var counted = context.Expect((side, message, _) => side is RelayDirection.FromServer && (message is CraftCountEvent || IsRefusal(message)));

            await context.SendAsync(new CraftCountRequest { Count = count }, cancellationToken).ConfigureAwait(false);

            switch (await counted.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false))
            {
                case CraftCountEvent { Count: > 0 } set:
                    count = set.Count;
                    break;
                case null:
                    return (CraftOutcome.NoAnswer, 0);
                default:
                    return (CraftOutcome.Refused, 0);
            }

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        var ended = context.Expect((side, message, _) => side is RelayDirection.FromServer && (message is CraftResultEvent || IsRefusal(message)));

        await context.SendAsync(new ExchangeReadyRequest { Step = ingredients, Ready = true }, cancellationToken).ConfigureAwait(false);

        return await ended.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) switch
        {
            CraftResultEvent { Result: CraftResult.Success } => (CraftOutcome.Done, count),
            CraftResultEvent { Result: CraftResult.Failed } => (CraftOutcome.Failed, 0),
            null => (CraftOutcome.NoAnswer, 0),
            _ => (CraftOutcome.Refused, 0),
        };
    }

    private static bool IsRefusal(Google.Protobuf.IMessage message)
    {
        return message is ExchangeErrorEvent or TextInformationEvent { Type: TextInformationType.Error };
    }
}
