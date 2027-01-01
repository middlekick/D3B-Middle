using D3B.Bot.Ledgers;

namespace D3B.Studio.Behaviors.Nodes;

/// <summary>At least some kamas spent by the character since midnight, as the limits count them (D793).</summary>
internal sealed class KamasSpent : ConditionNode<SpentValues>
{
    private readonly SpendingGate _gate;

    public KamasSpent(SpendingGate gate)
    {
        _gate = gate;
    }

    public override bool Holds(BehaviorView view, SpentValues values)
    {
        return _gate.TodayOf(view.State.Key) >= values.Kamas;
    }
}
