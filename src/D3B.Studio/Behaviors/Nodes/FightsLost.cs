namespace D3B.Studio.Behaviors.Nodes;

/// <summary>At least some fights lost since the run, or the step of a list, began (D793).</summary>
internal sealed class FightsLost : ConditionNode<CountValues>
{
    public override bool Holds(BehaviorView view, CountValues values)
    {
        return view.Lost >= values.Count;
    }
}
