using System.Collections.Frozen;

namespace D3B.Data.TreasureHunts;

/// <summary>What the clues look like: the graphics each is drawn with on the maps, by the clue's id (D659).</summary>
/// <remarks>
/// The client names its clues and draws them, and says nowhere which is which: these pairs are the project's own, each name
/// read against the client's pictures one by one. Ten of them are borne out by the hunt of 2026-12-29, whose flags all stood on
/// the first map of the way drawn with the clue. A clue left out was recognized on no picture, or on two that could each be it.
/// </remarks>
public static class ClueDrawings
{
    private static readonly FrozenDictionary<int, int[]> _graphics = new Dictionary<int, int[]>
    {
        [848] = [70547],
        [849] = [70573, 70574],
        [850] = [69528],
        [851] = [70558, 70559, 70560, 70561, 70562, 70563, 70564, 70565],
        [854] = [69588],
        [856] = [400312],
        [857] = [69589],
        [859] = [400313],
        [860] = [69604],
        [861] = [400314],
        [862] = [400315],
        [863] = [69643],
        [864] = [400311],
        [865] = [400328],
        [866] = [400329],
        [867] = [70544],
        [868] = [69462],
        [869] = [69642],
        [870] = [70553, 70554],
        [871] = [400318],
        [872] = [69646],
        [873] = [69647],
        [874] = [70578],
        [875] = [70548],
        [876] = [70551, 70552],
        [877] = [400327],
        [878] = [70579],
        [879] = [70545],
        [880] = [70555, 70556, 70557],
        [881] = [69627],
        [882] = [69450, 69451],
        [883] = [69468],
        [884] = [400319],
        [885] = [69517, 69518],
        [886] = [69631, 69632],
        [888] = [70534],
        [890] = [69524],
        [892] = [69611],
        [893] = [69460, 69465, 69466],
        [894] = [69457],
        [895] = [69649],
        [896] = [400330],
        [897] = [400331],
        [898] = [70539],
        [899] = [69456],
        [900] = [70537],
        [901] = [70575],
        [902] = [69420],
        [905] = [69530],
        [906] = [70531, 70533],
        [907] = [400310],
        [909] = [69624],
        [910] = [400317],
        [911] = [70576],
        [912] = [400316, 400320, 400321],
        [913] = [69411, 69412],
        [916] = [54480],
        [918] = [69601],
        [919] = [69453],
        [920] = [400322],
        [921] = [70572],
        [922] = [69458],
        [923] = [69502],
        [925] = [69482, 69485, 69513],
        [926] = [69476, 69498],
        [927] = [69438, 69443],
        [928] = [69505],
        [929] = [69431],
        [930] = [69486],
        [931] = [69492, 69516],
        [932] = [400324],
        [933] = [69445, 69477, 69510],
        [934] = [69432, 69433],
        [935] = [69495],
        [936] = [69503],
        [937] = [400336],
        [938] = [69487],
        [939] = [69479, 69500, 69512],
        [940] = [69474, 69481, 69499],
        [941] = [69504],
        [942] = [69478, 69488, 69489],
        [943] = [69436, 69442],
        [944] = [69472, 69490, 69507],
        [946] = [69424, 69425, 69426],
        [947] = [69437, 69441],
        [948] = [69434, 69515],
        [949] = [69473, 69497, 69508],
        [950] = [69444],
        [952] = [69493],
        [953] = [69483, 69501, 69511],
        [954] = [69475, 69496, 69509],
        [956] = [70546],
        [958] = [804957, 804961],
        [959] = [69413, 69414],
        [961] = [69623],
        [962] = [69463],
        [963] = [70549],
        [964] = [69633, 69634],
        [965] = [69419],
        [968] = [69464],
        [969] = [400334],
        [970] = [400333],
        [971] = [70541],
        [972] = [69650],
        [973] = [69467],
        [974] = [69461],
        [976] = [70568],
        [977] = [70550],
        [989] = [69417, 69418],
        [991] = [70566, 70567],
        [992] = [70543],
        [995] = [69613],
        [996] = [69615],
        [999] = [69592],
        [1001] = [69427, 69428, 69429],
        [1002] = [70571],
        [1003] = [70577],
        [1006] = [70538],
        [1007] = [69447],
        [1008] = [69526],
        [1009] = [69622],
        [1010] = [400335],
        [1011] = [69616, 69617],
        [1014] = [69618],
        [1015] = [400337],
        [1016] = [69415],
        [1017] = [69531],
        [1018] = [69454],
        [1019] = [69626],
        [1020] = [69621],
        [1021] = [69469, 69470],
        [1022] = [69449],
        [1023] = [69598],
        [1024] = [69594],
        [1025] = [54496, 69599],
        [1026] = [69629, 69630],
        [1030] = [69527],
        [1031] = [69583],
        [1033] = [69620],
    }.ToFrozenDictionary();

    /// <summary>Gets the clues whose graphics are known.</summary>
    public static IReadOnlyCollection<int> Known => _graphics.Keys;

    /// <summary>Gets the graphics of a clue.</summary>
    /// <param name="clueId">The clue.</param>
    /// <returns>Its graphics; none when they are not known.</returns>
    public static ReadOnlySpan<int> Of(int clueId)
    {
        return _graphics.GetValueOrDefault(clueId);
    }

    /// <summary>Tells whether a map shows a clue.</summary>
    /// <param name="drawings">The maps' graphics.</param>
    /// <param name="mapId">The map.</param>
    /// <param name="clueId">The clue.</param>
    /// <returns>Whether one of the clue's graphics is drawn on the map; no for a clue whose graphics are not known.</returns>
    public static bool IsOn(MapDrawings drawings, long mapId, int clueId)
    {
        ArgumentNullException.ThrowIfNull(drawings);

        return drawings.OfMap(mapId).IndexOfAny(Of(clueId)) >= 0;
    }
}
