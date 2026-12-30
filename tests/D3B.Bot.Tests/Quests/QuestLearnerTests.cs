using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Quests;

/// <summary>What is learned by watching a quest done, whoever does it (D664), and a notice read where it hangs (D665).</summary>
public sealed class QuestLearnerTests : IAsyncDisposable
{
    private readonly QuestBook _book = new([]);
    private readonly FakeTimeProvider _time = new();
    private readonly TestPlay _play;

    public QuestLearnerTests()
    {
        _play = new TestPlay([new QuestLearner(_book, () => _play!.Tables.Quests, _time)]);
    }

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static QuestObjectiveMetEvent Met(int questId, int objectiveId)
    {
        return new QuestObjectiveMetEvent { QuestId = questId, ObjectiveId = objectiveId };
    }

    [Fact]
    public async Task AnObjectiveMetTeachesTheTalkThatMetItThenTheElementThatMetItLast()
    {
        var (connection, _) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        connection.Client(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId });
        connection.Client(new NpcDialogReplyRequest { ReplyId = 6 });
        connection.Client(new NpcDialogReplyRequest { ReplyId = 7 });
        connection.Server(Met(TestPlay.GuidedQuestId, TestPlay.GuidedObjectiveId));

        Assert.Equal(new QuestLesson(TestPlay.GuidedObjectiveId, TestPlay.InsideMapId, TestPlay.WayNpcId, 0, [6, 7]), _book.LessonOf(TestPlay.GuidedObjectiveId));

        connection.Client(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = 5 });
        connection.Server(Met(TestPlay.GuidedQuestId, TestPlay.GuidedObjectiveId));

        Assert.Equal(new QuestLesson(TestPlay.GuidedObjectiveId, TestPlay.InsideMapId, 0, TestPlay.ChestElementId, []), _book.LessonOf(TestPlay.GuidedObjectiveId));
    }

    [Fact]
    public async Task WhatAFightOrACraftMeetsAndWhatCameLongAfterTeachNothing()
    {
        var (connection, _) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        connection.Client(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = 5 });
        connection.Server(Met(TestPlay.SoulsQuestId, TestPlay.SoulsObjectiveId));
        connection.Server(Met(TestPlay.BossQuestId, TestPlay.BossObjectiveId));
        _time.Advance(TimeSpan.FromMinutes(1));
        connection.Server(Met(TestPlay.GuidedQuestId, TestPlay.GuidedObjectiveId));

        Assert.All([TestPlay.SoulsObjectiveId, TestPlay.BossObjectiveId, TestPlay.GuidedObjectiveId], id => Assert.Null(_book.LessonOf(id)));
    }

    [Fact]
    public async Task AStepThePlayerShowsIsKeptWholeAndNoSingleActReplacesIt()
    {
        const int itemUid = 12;

        var (connection, _) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        // What was done before he said so is no part of it.
        connection.Client(new InteractiveUseRequest { ElementId = 9, SkillInstanceId = 5 });
        _time.Advance(TimeSpan.FromMinutes(1));
        _book.Show(TestPlay.GuidedQuestId, _time.GetUtcNow());
        connection.Server(new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = itemUid, ItemId = TestPlay.Bread, Quantity = 1 }, Position = InventoryItem.NotWorn } });
        connection.Client(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = 5 });
        _time.Advance(TimeSpan.FromMinutes(1));
        connection.Client(new ObjectUseRequest { Uid = itemUid });
        connection.Client(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId });
        connection.Client(new NpcDialogReplyRequest { ReplyId = 6 });

        // Long after, a fight for one: the step was shown, however long its last act took.
        _time.Advance(TimeSpan.FromMinutes(3));
        connection.Server(Met(TestPlay.GuidedQuestId, TestPlay.GuidedObjectiveId));

        QuestAct[] acts = [new(TestPlay.InsideMapId, 0, TestPlay.ChestElementId, 0, []), new(TestPlay.InsideMapId, 0, 0, TestPlay.Bread, []), new(TestPlay.InsideMapId, TestPlay.WayNpcId, 0, 0, [6])];

        Assert.Equal(acts, _book.LessonOf(TestPlay.GuidedObjectiveId)!.Acts);

        _book.Shown(TestPlay.GuidedQuestId);
        connection.Client(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = 5 });
        connection.Server(Met(TestPlay.GuidedQuestId, TestPlay.GuidedObjectiveId));

        Assert.Equal(acts, _book.LessonOf(TestPlay.GuidedObjectiveId)!.Acts);
    }

    [Fact]
    public async Task ANoticeAskedForTeachesWhereItHangs()
    {
        var (connection, _) = await _play.EnterAsync(301, TestPlay.InsideMapId);

        connection.Client(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = 5 });
        connection.Client(new WantedNoticeRequest { QuestId = TestPlay.NoticeQuestId });

        Assert.Equal(new WantedNotice(TestPlay.InsideMapId, TestPlay.ChestElementId, TestPlay.NoticeQuestId), _book.Notices[TestPlay.NoticeQuestId]);
    }
}
