namespace D3B.App.ViewModels.Smithmagic;

/// <summary>Where the items to crush come from (D690).</summary>
internal enum CrushSource
{
    /// <summary>Bought in the auction house.</summary>
    Bought,

    /// <summary>Crafted from their ingredients.</summary>
    Crafted,

    /// <summary>Carried by the character, or in its bank as last seen.</summary>
    Held,

    /// <summary>Dropped by monsters.</summary>
    Dropped,
}
