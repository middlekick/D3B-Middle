namespace D3B.Engine.World;

/// <summary>Orders the stops of a loop so that it is short (D708).</summary>
/// <remarks>
/// The nearest stop first, then stops moved and stretches turned round while that shortens the loop: not the shortest there is, but never longer
/// than the order given. The distances may differ one way and the other, as the world's do.
/// </remarks>
public static class LoopOrder
{
    /// <summary>Orders stops into a loop.</summary>
    /// <param name="count">How many stops.</param>
    /// <param name="changes">The map changes from a stop to another; a large number for one no way leads to.</param>
    /// <param name="closes">Whether the loop comes back to its first stop; an open course keeps its first and last stops.</param>
    /// <returns>The stops, the first given first.</returns>
    public static int[] Of(int count, Func<int, int, int> changes, bool closes = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(changes);

        int[] given = [.. Enumerable.Range(0, count)];

        if (count < 4)
            return given;

        var fixedEnd = closes ? count : count - 1;
        var first = Improve(given, changes, closes, fixedEnd);
        var second = Improve(Nearest(count, changes, closes), changes, closes, fixedEnd);

        return LengthOf(second, changes, closes) < LengthOf(first, changes, closes) ? second : first;
    }

    /// <summary>Counts the map changes of a course.</summary>
    /// <param name="order">The stops, in their order.</param>
    /// <param name="changes">The map changes from a stop to another.</param>
    /// <param name="closes">Whether it comes back to its first stop.</param>
    /// <returns>The map changes.</returns>
    public static long LengthOf(IReadOnlyList<int> order, Func<int, int, int> changes, bool closes = true)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(changes);

        long length = 0;

        for (var i = 0; i + 1 < order.Count; i++)
            length += changes(order[i], order[i + 1]);

        return closes && order.Count > 1 ? length + changes(order[^1], order[0]) : length;
    }

    private static int[] Nearest(int count, Func<int, int, int> changes, bool closes)
    {
        var order = new List<int> { 0 };
        var left = Enumerable.Range(1, closes ? count - 1 : count - 2).ToList();

        while (left.Count > 0)
        {
            var next = left.MinBy(stop => changes(order[^1], stop));

            left.Remove(next);
            order.Add(next);
        }

        if (!closes)
            order.Add(count - 1);

        return [.. order];
    }

    private static int[] Improve(int[] order, Func<int, int, int> changes, bool closes, int end)
    {
        var best = LengthOf(order, changes, closes);
        var improved = true;

        while (improved)
        {
            improved = false;

            for (var i = 1; i < end; i++)
            {
                for (var j = 1; j < end; j++)
                {
                    if (i == j)
                        continue;

                    int[] tried = [.. order];

                    if (i < j)
                    {
                        Array.Reverse(tried, i, j - i + 1);

                        if (Keep(tried))
                            continue;

                        tried = [.. order];
                    }

                    // The stop i put at the place of j, those between them moved by one.
                    var stop = tried[i];

                    if (i < j)
                        Array.Copy(tried, i + 1, tried, i, j - i);
                    else
                        Array.Copy(tried, j, tried, j + 1, i - j);

                    tried[j] = stop;
                    Keep(tried);
                }
            }
        }

        return order;

        bool Keep(int[] tried)
        {
            var length = LengthOf(tried, changes, closes);

            if (length >= best)
                return false;

            best = length;
            order = tried;
            improved = true;

            return true;
        }
    }
}
