using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Quests;
using D3B.Data.Tests;
using D3B.Storage.Quests;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Storage.Tests.Quests;

public sealed class QuestRecorderTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public async Task WhatWasLearnedLastOfAnObjectiveAndOfANoticeIsKnownFromOneRunToTheNext()
    {
        var path = _directory.Combine("d3b.db");
        var last = new QuestLesson(9_080, 191_104_002, 1_088, 0, [6, 7]) { Acts = [new QuestAct(191_104_000, 0, 12, 0, []), new QuestAct(191_104_002, 0, 0, 468, []), new QuestAct(191_104_002, 1_088, 0, 0, [6, 7])] };

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var book = first.Services.GetRequiredService<QuestBook>();

            book.Learn(new QuestLesson(9_080, 191_104_000, 0, 12, []));
            book.Learn(last);
            book.Learn(last);
            book.Learn(new WantedNotice(191_104_002, 55, 630));
            await first.Services.GetRequiredService<QuestRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<QuestBook>();

        Assert.Equal(last, known.LessonOf(9_080));
        Assert.Equal(new WantedNotice(191_104_002, 55, 630), known.Notices[630]);
        Assert.Equal(WantedNotice.Measured.Count + 1, known.Notices.Count);
    }

    [Fact]
    public async Task AStepForgottenIsNoLongerKnownTheNextTimeAndOnePutBackIs()
    {
        var path = _directory.Combine("d3b.db");
        var (gone, back) = (new QuestLesson(1, 191_104_000, 0, 12, []), new QuestLesson(2, 191_104_000, 5, 0, [3]));

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var book = first.Services.GetRequiredService<QuestBook>();

            book.Learn(gone);
            book.Learn(back);
            await first.Services.GetRequiredService<QuestRecorder>().WrittenAsync();

            Assert.Equal([gone, back], book.Lessons);
            Assert.Equal(gone, book.Forget(1));
            Assert.Null(book.Forget(1));
            book.Learn(book.Forget(2)!);
            Assert.Equal([back], book.Lessons);
            await first.Services.GetRequiredService<QuestRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();

        Assert.Equal([back], next.Services.GetRequiredService<QuestBook>().Lessons);
    }

    [Fact]
    public async Task TheStepsLeftToThePlayerAndTheTimesMeasuredAreKnownTheNextTime()
    {
        var path = _directory.Combine("d3b.db");
        var at = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var hand = new QuestHand(new CharacterKey(7, 80_000), "Meneuse", 900, 9_001, GameText.Of(LocalizedText.Invariant("{0} is not offered"), GameTextValue.Number(3)), at);

        await using (var first = await new TestStorage(path).StartedAsync())
        {
            var book = first.Services.GetRequiredService<QuestBook>();

            book.Hands.Leave(hand);
            book.Hands.Leave(hand with { ObjectiveId = 9_002 });
            book.Hands.Done(hand.Character, 900, at.AddHours(1), objective => objective is 9_002);

            for (var i = 0; i < QuestTimes.Enough; i++)
                book.Times.Note(new QuestTime(QuestStepKind.Talk, 30 + i, at));

            await first.Services.GetRequiredService<QuestRecorder>().WrittenAsync();
        }

        await using var next = await new TestStorage(path).StartedAsync();
        var known = next.Services.GetRequiredService<QuestBook>();

        Assert.Equal([(9_001, null), (9_002, at.AddHours(1))], known.Hands.All.Values.OrderBy(kept => kept.ObjectiveId).Select(kept => (kept.ObjectiveId, kept.DoneAt)));
        Assert.Equal(("Meneuse", at, hand.Reason.Values[0]), (known.Hands.All[(hand.Character, 900, 9_001)].Name, known.Hands.All[(hand.Character, 900, 9_001)].At, known.Hands.All[(hand.Character, 900, 9_001)].Reason.Values[0]));
        Assert.Equal(TimeSpan.FromSeconds(32), known.Times.Of(QuestStepKind.Talk).Usual);
    }
}
