namespace D3B.Bot.Smithmagic;

/// <summary>A characteristic of an equipment carried: what it was rolled at, against what it may be (D670).</summary>
/// <param name="EffectId">The effect's id.</param>
/// <param name="Characteristic">The characteristic it changes.</param>
/// <param name="Value">What the item has, 0 for a line it lost.</param>
/// <param name="Min">The least the item is rolled at, 0 for a line it never has.</param>
/// <param name="Max">The most the item is rolled at, 0 for a line it never has.</param>
/// <param name="PointWeight">What a point weighs, negative for a penalty.</param>
public sealed record JetLine(int EffectId, int Characteristic, int Value, int Min, int Max, double PointWeight)
{
    /// <summary>Gets whether the line takes from the character, which no rune mends.</summary>
    public bool IsPenalty => PointWeight < 0;

    /// <summary>Gets whether a rune put there a line the item never has.</summary>
    public bool IsExotic => Max is 0;

    /// <summary>Gets whether the line is above the most the item is rolled at.</summary>
    public bool IsOver => !IsExotic && !IsPenalty && Value > Max;

    /// <summary>Gets what the line weighs, nothing for a penalty.</summary>
    public double Weight => IsPenalty ? 0 : Value * PointWeight;

    /// <summary>Gets the value aimed at.</summary>
    /// <param name="percent">How far from the least to the most, in percent.</param>
    /// <returns>The value.</returns>
    public int Goal(int percent)
    {
        return Min + (int)Math.Round((Max - Min) * percent / 100.0, MidpointRounding.AwayFromZero);
    }
}
