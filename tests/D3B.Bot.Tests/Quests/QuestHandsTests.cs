using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Quests;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Quests;

public sealed class QuestHandsTests
{
    private static readonly DateTimeOffset _now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static QuestHand Hand(int questId, int objectiveId, string reason = "Stopped", DateTimeOffset? at = null)
    {
        return new QuestHand(TestPlay.Key, "Meneuse", questId, objectiveId, GameText.Of(LocalizedText.Invariant(reason)), at ?? _now);
    }

    [Fact]
    public void AStepLeftAgainKeepsItsDateAndSaysTheLastReason()
    {
        var hands = new QuestHands();
        var changed = new List<QuestHand>();

        hands.Changed += changed.Add;
        hands.Leave(Hand(1, 10));
        hands.Leave(Hand(1, 10, at: _now.AddHours(1)));
        hands.Leave(Hand(1, 10, "Refused", _now.AddHours(2)));

        var hand = Assert.Single(hands.All.Values);

        Assert.Equal((_now, "Refused", 2), (hand.At, hand.Reason.Format.In(System.Globalization.CultureInfo.InvariantCulture), changed.Count));

        hands.Done(TestPlay.Key, 1, _now.AddHours(3));
        hands.Leave(Hand(1, 10, at: _now.AddDays(1)));

        Assert.Equal((_now.AddDays(1), true), (Assert.Single(hands.All.Values).At, Assert.Single(hands.All.Values).IsOpen));
    }

    [Fact]
    public async Task TheServersWordClosesWhatThePlayerDid()
    {
        await using var play = TestPlay.WithAnOpenSubArea();
        var hands = new QuestHands();
        var state = CharacterState.Chosen(TestPlay.Key, TestPlay.Chosen().Success.Character) with
        {
            Quests = ImmutableSortedDictionary<int, QuestProgress>.Empty.Add(TestPlay.ZoneQuestId, new QuestProgress(null, [TestPlay.LastObjectiveId])).Add(TestPlay.NextQuestId, new QuestProgress(null, [])),
            FinishedQuests = [TestPlay.SoulsQuestId, TestPlay.OfferingQuestId],
        };

        hands.Leave(Hand(TestPlay.ZoneQuestId, TestPlay.BringObjectiveId));
        hands.Leave(Hand(TestPlay.ZoneQuestId, TestPlay.LastObjectiveId));
        hands.Leave(Hand(TestPlay.NextQuestId, 0));
        hands.Leave(Hand(TestPlay.SoulsQuestId, 0));

        // The day's offering, done another day, is no proof.
        hands.Leave(Hand(TestPlay.OfferingQuestId, 0));
        hands.Follow(state, play.Tables.Quests, _now);

        Assert.Equal([(TestPlay.ZoneQuestId, TestPlay.LastObjectiveId), (TestPlay.OfferingQuestId, 0)], hands.All.Values.Where(hand => hand.IsOpen).Select(hand => (hand.QuestId, hand.ObjectiveId)).Order());
    }
}
