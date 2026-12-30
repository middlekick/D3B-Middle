namespace D3B.App.ViewModels.Prices;

/// <summary>Where an item comes from first (D685).</summary>
internal enum ItemSource
{
    /// <summary>Bought, given by a quest, or not known.</summary>
    Other,

    /// <summary>A profession gathers it.</summary>
    Gathered,

    /// <summary>A monster of the open world drops it.</summary>
    Dropped,

    /// <summary>A profession crafts it.</summary>
    Crafted,
}
