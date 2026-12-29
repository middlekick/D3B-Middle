namespace D3B.Engine.Criteria;

/// <summary>One condition of a criterion, such as <c>Qf=610</c> (D648).</summary>
/// <param name="Code">Its two-letter code.</param>
/// <param name="Comparison">Its operator.</param>
/// <param name="Value">Its first argument; <see langword="null"/> when it is not a number.</param>
public readonly record struct CriterionCondition(string Code, char Comparison, long? Value);
