using D3B.Data.Mounts;
using D3B.Scripts.Unity;

namespace D3B.Scripts.Extract;

/// <summary>Reads the mounts bred in the paddocks, the pairs each is born of and the fuels of a paddock's gauges (D721).</summary>
/// <remarks>
/// The mounts of generation 0 are left out: they neither breed nor are born. The extraction fails when the mounts' three gauges, the
/// moods they rise in or the parts of a paddock's gauge are no longer what the breeding's rules were read from.
/// </remarks>
internal static class MountsExtractor
{
    private const int FuelType = 326;
    private const int Gauges = 6;

    private static readonly string[] _tables = ["rides", "ridegauges", "paddockgauges", "items"];

    // By the client's id: love, maturity, stamina.
    private static readonly (long Id, long Least, long Most)[] _moods = [(1, MountCatalog.Calm, 5_001), (2, -MountCatalog.MaturityReach, MountCatalog.MaturityReach), (3, -5_000, MountCatalog.Calm - 1)];

    public static IReadOnlyList<string> Inputs(ClientInstall client)
    {
        return [.. _tables.Select(table => UnityDataTable.PathOf(client, table))];
    }

    public static MountCatalog Read(ClientInstall client)
    {
        var gauges = UnityDataTable.ReadById(client, "ridegauges").Select(gauge => (gauge.Integer("id"), gauge.Integer("minMood"), gauge.Integer("maxMood"), gauge.Integer("maxValue")));

        if (!gauges.Order().SequenceEqual(_moods.Select(mood => (mood.Id, mood.Least, mood.Most, (long)MountCatalog.FullGauge))))
            throw new InvalidDataException("The mounts' gauges are not those the breeding's rules were read from.");

        var parts = UnityDataTable.ReadById(client, "paddockgauges")
            .Select(gauge => gauge.Items("tierMaxValues").Select(tier => new PaddockTier((int)tier.Integer("tier"), (int)tier.Integer("consumptionTick"))).OrderBy(tier => tier.Cap).ToArray())
            .ToArray();

        if (parts.Length is not Gauges || parts.Any(own => !own.SequenceEqual(parts[0])))
            throw new InvalidDataException("The paddocks' gauges no longer have the same parts.");

        var records = UnityDataTable.ReadById(client, "rides").Where(ride => ride.Integer("generation") > 0).ToDictionary(ride => ride.Integer("id"));
        var mounts = new List<Mount>();
        var pairs = new List<MountPair>();

        foreach (var ride in records.Values.OrderBy(ride => ride.Integer("linkedItemGid")))
        {
            var own = ride.Items("parents").Select(pair => new MountPair((int)records[pair.Integer("parent1")].Integer("linkedItemGid"), (int)records[pair.Integer("parent2")].Integer("linkedItemGid"))).ToArray();

            mounts.Add(new Mount((int)ride.Integer("linkedItemGid"), (int)ride.Integer("id"), (MountSpecies)ride.Integer("speciesId"), (int)ride.Integer("generation"), pairs.Count, own.Length));
            pairs.AddRange(own);
        }

        var (items, references) = UnityDataTable.ReadByIdWithReferences(client, "items");
        var fuels = new List<PaddockFuel>();

        foreach (var item in items.Where(item => item.Integer("typeId") is FuelType).OrderBy(item => item.Integer("id")))
        {
            var effect = item.Items("possibleEffects").Select(effect => references[effect.Reference("rid")]).First(effect => MountCatalog.FuelEffects.ContainsKey((int)effect.Integer("actionId")));
            var cap = (int)(effect.Integer("diceNum") * effect.Integer("diceSide"));

            // The best fuels have no limit but the gauge's own.
            fuels.Add(new PaddockFuel((int)item.Integer("id"), MountCatalog.FuelEffects[(int)effect.Integer("actionId")], (int)effect.Integer("value"), cap > 0 ? cap : parts[0][^1].Cap));
        }

        Console.WriteLine($"Mounts: {mounts.Count:N0}, {pairs.Count:N0} pairs of parents, {fuels.Count:N0} fuels");

        return new MountCatalog(mounts.ToArray(), pairs.ToArray(), fuels.ToArray(), parts[0]);
    }
}
