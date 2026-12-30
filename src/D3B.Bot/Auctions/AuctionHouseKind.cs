namespace D3B.Bot.Auctions;

/// <summary>The auction houses the bot sells in and reads the prices of (D642, D693).</summary>
public enum AuctionHouseKind
{
    /// <summary>The resources' house, which takes the inventory's resources, miscellaneous ones included.</summary>
    Resources,

    /// <summary>The consumables' house.</summary>
    Consumables,

    /// <summary>The equipments' house, which takes trophies and Dofus too.</summary>
    Equipment,

    /// <summary>The smithmagic runes' house, with what else smithmagic uses.</summary>
    Runes,

    /// <summary>The creatures' house: pets, mounts, what they eat and what catches them.</summary>
    Creatures,

    /// <summary>The souls' house: the archmonsters' and the dungeons' guardians' captured souls, and the empty stones.</summary>
    Souls,

    /// <summary>The cosmetics' house.</summary>
    Cosmetics,
}
