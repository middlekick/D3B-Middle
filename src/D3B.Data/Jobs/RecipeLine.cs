using System.Runtime.InteropServices;

namespace D3B.Data.Jobs;

/// <summary>An ingredient of an item a profession crafts (D684).</summary>
/// <remarks>Unmanaged and packed, as every row of a pack's table. The item's own level is the one its recipe asks of the job.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct RecipeLine
{
    /// <summary>Gets the crafted item's id.</summary>
    public int ItemId { get; }

    /// <summary>Gets the id of the job that crafts it.</summary>
    public int JobId { get; }

    /// <summary>Gets the ingredient's id.</summary>
    public int IngredientId { get; }

    /// <summary>Gets how many of the ingredient one craft takes.</summary>
    public int Quantity { get; }

    /// <summary>Gets the id of the skill that crafts it, which the workshops offer (D703).</summary>
    public int SkillId { get; }

    /// <summary>Initializes a new instance of the <see cref="RecipeLine"/> struct.</summary>
    /// <param name="itemId">The crafted item's id.</param>
    /// <param name="jobId">The job's id.</param>
    /// <param name="ingredientId">The ingredient's id.</param>
    /// <param name="quantity">How many one craft takes.</param>
    /// <param name="skillId">The skill's id.</param>
    public RecipeLine(int itemId, int jobId, int ingredientId, int quantity, int skillId)
    {
        ItemId = itemId;
        JobId = jobId;
        IngredientId = ingredientId;
        Quantity = quantity;
        SkillId = skillId;
    }
}
