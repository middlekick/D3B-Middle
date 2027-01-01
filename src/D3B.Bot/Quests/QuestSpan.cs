namespace D3B.Bot.Quests;

/// <summary>A time and how far it may be from it (D812).</summary>
/// <param name="Least">The time at best.</param>
/// <param name="Usual">The usual one.</param>
/// <param name="Most">The time at worst.</param>
public readonly record struct QuestSpan(TimeSpan Least, TimeSpan Usual, TimeSpan Most)
{
    /// <summary>Adds two times.</summary>
    /// <param name="one">One.</param>
    /// <param name="other">The other.</param>
    /// <returns>Both, one after the other.</returns>
    public static QuestSpan operator +(QuestSpan one, QuestSpan other)
    {
        return new QuestSpan(one.Least + other.Least, one.Usual + other.Usual, one.Most + other.Most);
    }

    /// <summary>Repeats a time.</summary>
    /// <param name="one">It.</param>
    /// <param name="count">How many times.</param>
    /// <returns>All of them.</returns>
    public static QuestSpan operator *(QuestSpan one, int count)
    {
        return new QuestSpan(one.Least * count, one.Usual * count, one.Most * count);
    }

    /// <summary>Adds two times.</summary>
    /// <param name="one">One.</param>
    /// <param name="other">The other.</param>
    /// <returns>Both, one after the other.</returns>
    public static QuestSpan Add(QuestSpan one, QuestSpan other)
    {
        return one + other;
    }

    /// <summary>Repeats a time.</summary>
    /// <param name="one">It.</param>
    /// <param name="count">How many times.</param>
    /// <returns>All of them.</returns>
    public static QuestSpan Multiply(QuestSpan one, int count)
    {
        return one * count;
    }
}
