namespace D3B.Bot.Crafting;

/// <summary>What a harvest and a craft give a profession (D786).</summary>
public static class JobLearning
{
    /// <summary>A profession's highest level.</summary>
    public const int HighestLevel = 200;

    // Past this many levels above an item, its craft teaches nothing more.
    private const int WidestGap = 100;

    /// <summary>Gets the experience a level starts at: measured on levels 9 to 66.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The experience.</returns>
    public static long FloorOf(int level)
    {
        return 10L * level * (level - 1);
    }

    /// <summary>Gets what gathering a resource once gives: measured on 2,851 harvests of levels 1, 20, 40 and 60, without the days' bonuses.</summary>
    /// <param name="itemLevel">The resource's level.</param>
    /// <returns>The experience.</returns>
    public static int OfHarvest(int itemLevel)
    {
        return 10 + (itemLevel / 5);
    }

    /// <summary>Estimates what one craft of an item gives, before the share its type keeps, which the client's data does not tell D3B.</summary>
    /// <remarks>The rule of the client of Dofus 2. Of the two items the captures hold crafts of, one gave it exactly and a bread half of it: <see cref="CraftBook.ShareOf"/> says how much of it an item gave.</remarks>
    /// <param name="itemLevel">The item's level.</param>
    /// <param name="jobLevel">The profession's.</param>
    /// <returns>The experience, whole or not.</returns>
    public static double OfCraft(int itemLevel, int jobLevel)
    {
        return jobLevel - WidestGap > itemLevel ? 0 : 20 * itemLevel / ((Math.Pow(Math.Max(0, jobLevel - itemLevel), 1.1) / 10) + 1);
    }
}
