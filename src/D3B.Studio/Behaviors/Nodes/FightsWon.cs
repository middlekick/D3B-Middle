namespace D3B.Studio.Behaviors.Nodes;

/// <summary>At least some fights won since the run, or the step of a list, began (D793).</summary>
internal sealed class FightsWon : ConditionNode<CountValues>
{
    public override bool Holds(BehaviorView view, CountValues values)
    {
        return view.Won >= values.Count;
    }
}
