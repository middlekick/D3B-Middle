# The quests' blockages seen in game, each at its cause (D725 to D730)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D725: A text opened by an element is a dialog to leave

*2026-12-31, from the owner's quests of 30 and 31 December, by hand and by D3B 22 to 27: "analyse et corrige".*

- **Measured**: a mural used in "Open Source" opened a text, and the server then refused every walk of the bot, thirteen in a row, until the client sent `DialogLeaveRequest`. The message that opens it was not mapped,
  so the bot thought itself free and gave the objective up.
- It is `DocumentReadingBeginEvent` in the public protocol of the same build (AerafalDev/Dofus-Protocol, MIT); mapping format 44 pins it. Ten were found in two captures.
- `CharacterState.Document` holds it and counts as a dialog; the quests leave it at once, objective met or not.

## D726: A finished quest whose details come late is not under way again

*2026-12-31.*

- **Measured** on quests 148, 149, 836 and 837: the client asks for a quest's details as it ends, and the answer comes after `QuestFinishedEvent`, with no objective left. The state put the quest back among those under
  way; the bot then found nothing to do in it, said so and waited for the player.
- Details with nothing left to do no longer bring back a quest finished. One with an active objective, repeated, still does.

## D727: Journeys know the character's quests and achievements

*2026-12-31.*

- Of the world graph's 1,032 ways with a criterion, 397 ask about quests, and 80 about achievements. D645 and D648 gave those facts to the quests' starts alone, so a journey held each of these ways for shut, whatever the character had done.
- `WorldTravel.JourneyFactsOf` gives them to every journey; `QuestActivity.JourneyRules` adds how far each objective is, which only the quests' tables tell.
- `CE>0`, on 74 ways, is held for true: the owner's character took one of them five times. Other uses of `CE` stay unknown.

## D728: A cell that drops the character is remembered, and a walk cut short goes on

*2026-12-31.*

- **Measured** in the Wabbits' caves, map 106694150: the server shows only the first cells of a walk, up to a cell where it stops it, then refuses it as the client confirms. From three cells, 176, 273 and 413, it names
  another map right after: the character fell. Nothing in the client's map data tells these cells. The bot took the same path back, and fell eleven times in a row.
- A walk stopped on its way goes on from there, as long as less is left to walk; before, the door it led to was given up, and the journey with it.
- A cell the character fell from is gone round by every walk until D3B is closed. With no way round, there is no path, and the journey looks for another.
- **Known limit**: it has to fall once from each cell on its way, some three seconds each time.

## D729: A quest's objective is tried where it is said to be first

*2026-12-31.*

- An objective with coordinates is looked for there before a hunt for what drops the item its words name, unless they ask for a fight. Measured: eight minutes of fights in caves for a wood that lay at the coordinates given.
- At coordinates many maps share, the surface comes before the caves and houses.
- The objective's own maps come before the NPCs met on the way; on them, those its words or the guide name, then the elements, then the other NPCs.
- A reply the server marks for the objective, given twice for nothing, is not given again until the quest goes on (D680). Measured: one that waited for four other objectives, given five times, then five more.
- On the made-up server's 157 quests, as many are finished, 138, with a tenth fewer talks.

## D730: The stable names a mount by its ride, not by its item

*2026-12-31, corrects D723.*

- D723 said that no capture holds a stable, and read field 11 as the item. Two captures hold one: its 36 mounts are all in the client's table of rides by that number, none in the items'.
- The field is `ride_id`, turned into the item by `MountCatalog`. A stable read by test 27 is read right once it is opened again. Mating and cloning were still never captured.
