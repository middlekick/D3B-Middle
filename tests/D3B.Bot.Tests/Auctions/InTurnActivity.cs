using D3B.Bot.Activities;
using D3B.Bot.Runtime;

namespace D3B.Bot.Tests.Auctions;

/// <summary>Plays activities one after the other in one run, as a sequence plays the passes of a step it repeats.</summary>
internal sealed class InTurnActivity : BotActivity
{
    private readonly Queue<BotActivity> _left;

    public InTurnActivity(IEnumerable<BotActivity> activities)
    {
        _left = new Queue<BotActivity>(activities);
    }

    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (!await _left.Peek().StepAsync(context, cancellationToken).ConfigureAwait(false))
            _left.Dequeue();

        return _left.Count > 0;
    }
}
