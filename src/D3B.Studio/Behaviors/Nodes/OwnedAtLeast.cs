using D3B.Bot.Banks;
using D3B.Bot.Fighting;

namespace D3B.Studio.Behaviors.Nodes;

/// <summary>How many of some items the character has, its bags and what its bank held when it was last read, at least an amount (D824).</summary>
internal sealed class OwnedAtLeast : ConditionNode<AmountValues>
{
    private readonly BankLedger _banks;

    /// <summary>Initializes a new instance of the <see cref="OwnedAtLeast"/> class.</summary>
    /// <param name="banks">What each account's bank held when it was last read.</param>
    public OwnedAtLeast(BankLedger banks)
    {
        _banks = banks;
    }

    public override bool Holds(BehaviorView view, AmountValues values)
    {
        var bank = _banks.TryGet(view.State.Key.AccountId, view.State.ServerId, out var known) ? known : null;

        return values.Items.Sum(item => FightGoals.Held(item, view.State, bank)) >= values.Amount;
    }
}
