using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Localization;

namespace D3B.Studio.Behaviors.Nodes;

/// <summary>Goes to the nearest bank and puts in it every one of some items the bags hold (D824); nothing to put in is no journey.</summary>
internal sealed class BankItems : ActionNode<ItemsValues>
{
    private const int MostTries = 6;

    public override async Task RunAsync(ActionContext context, ItemsValues values, CancellationToken cancellationToken)
    {
        var bot = context.Bot!;

        if (!bot.State.Inventory.Values.Any(stack => !stack.IsWorn && values.Items.Contains(stack.ItemId)))
            return;

        // Busy is an exchange or a dialog the player opened: it is waited for a while, as an activity does.
        for (var tries = 1; ; tries++)
        {
            var outcome = await bot.BankAsync(stack => values.Items.Contains(stack.ItemId), 0, cancellationToken).ConfigureAwait(false);

            if (outcome is BankOutcome.Done)
                return;

            if (outcome is not BankOutcome.Busy || tries >= MostTries)
                throw new ActivityException($"The items could not be put in the bank: {outcome}.", GameText.Of(BehaviorTexts.Text("BankItemsFailed")));

            await Task.Delay(BusyWait.Delay, bot.Time, cancellationToken).ConfigureAwait(false);
        }
    }
}
