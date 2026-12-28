namespace D3B.Bot.Quests;

/// <summary>A notice of a militia's board, which starts its quest (D645).</summary>
/// <param name="MapId">The board's map.</param>
/// <param name="ElementId">The notice's element on it.</param>
/// <param name="QuestId">The quest it starts.</param>
public sealed record WantedNotice(long MapId, int ElementId, int QuestId)
{
    /// <summary>Gets the notices measured, on the owner's tour of the five boards, client 3.8.4.9: the client's table names no start for them.</summary>
    public static IReadOnlyList<WantedNotice> Measured { get; } =
    [
        .. On(192_413_706, (516_005, 32), (516_006, 116), (516_007, 118), (516_008, 117), (516_009, 34), (516_010, 33), (516_011, 115), (516_012, 30), (516_013, 29), (516_014, 119), (516_015, 35)),
        .. On(95_686_149, (484_126, 1_430), (500_394, 1_674), (510_952, 1_857), (510_953, 1_855), (510_954, 1_856), (510_955, 1_852)),
        .. On(95_687_173, (488_235, 1_622), (488_236, 1_626), (488_237, 1_624), (488_238, 1_627), (488_240, 1_623), (488_241, 1_628)),
        .. On(
            217_449_476,
            (522_348, 1_930),
            (522_349, 1_927),
            (522_353, 1_933),
            (522_356, 1_922),
            (522_358, 1_929),
            (522_369, 1_932),
            (522_388, 1_687),
            (522_389, 1_686),
            (522_391, 1_688),
            (522_395, 1_684),
            (522_397, 1_681),
            (522_398, 1_680),
            (522_399, 1_685),
            (523_690, 1_682),
            (523_691, 1_923),
            (523_692, 1_924),
            (523_695, 1_928),
            (523_696, 1_683)),
        .. On(54_536_209, (457_616, 544), (457_617, 545), (457_618, 546), (457_730, 547), (457_732, 549), (480_614, 548)),
    ];

    private static IEnumerable<WantedNotice> On(long mapId, params (int ElementId, int QuestId)[] notices)
    {
        return notices.Select(notice => new WantedNotice(mapId, notice.ElementId, notice.QuestId));
    }
}
