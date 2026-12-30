using D3B.Bot.Activities;

namespace D3B.Bot.Tests.Activities;

internal sealed class TestPlaceZones : IPlaceZones
{
    private readonly Dictionary<string, IReadOnlySet<long>> _zones = [];
    private readonly Dictionary<string, long[]> _loops = [];

    public TestPlaceZones Add(string zone, params long[] maps)
    {
        _zones[zone] = maps.ToHashSet();

        return this;
    }

    public TestPlaceZones Loop(string zone, params long[] maps)
    {
        _loops[zone] = maps;

        return Add(zone, maps);
    }

    public IReadOnlyList<long> LoopOf(string zone)
    {
        return _loops.GetValueOrDefault(zone, []);
    }

    public bool TryResolve(string zone, out IReadOnlySet<long> maps)
    {
        return _zones.TryGetValue(zone, out maps!);
    }
}
