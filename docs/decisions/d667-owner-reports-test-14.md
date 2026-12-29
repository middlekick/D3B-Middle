# The owner's reports on test 14 (D667 to D669)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). They correct
[D643](d643-quests-achievements.md) and [D565](d565-capture-gear.md).

## D667: The achievements finished are the character's own, not the account's

*2026-12-29, the owner's report: an achievement never done by one character stood as done, and the ticked ones were not played for.*

- **Cause.** The server lists the account's achievements, an entry for each character that finished one. Of the 763 entries of a
  capture, 146 are the character's own, of eleven characters. D643 read the achievement and not whose it is.
- **What it broke.** The list's marks, the hunt, which left out what another character had done though it was ticked, and the `OA`
  criterion.
- **Fix.** `FinishedAchievement.character_id`, mapping format 36, and the state keeps the character's own, in the list and in each
  new one. The quests' list needs nothing: it is the character's.
- **Beside it**, the first run from the list walked sixty maps: the character carried no kamas, so no zaap. Left as it is.

## D668: The soul capture is cast as the fight is about to end

*2026-12-29, the owner's ask; it replaces D565's cast at the first chance.*

- **Why.** Its state lasts two turns and the spell comes back every three: cast at the start, it was over before most fights were.
- **When.** Once the enemies' life is within what they lost at most from one of the character's turns to the next, allies included, or
  once the side's best damage beats them in a turn and a half: the cast's 4 AP are lost to this turn, and the state covers the next.
- **Not measured**: no capture holds a soul taken. A fight that ends far sooner than foreseen still ends without one.

## D669: The Library shows the profiles in their folders, and one is made from its header

*2026-12-29, the owner's ask: folders to sort the automations.*

- Folders existed (D515) but only in a view of their own, behind a button. By kind, the profiles' heading now holds its folders: made
  from the header, filled by dragging or by « Move to ». An empty folder shows there; one that holds only other kinds does not.
- The menus that give a character a profile list them by folder, its name before the behavior's.
- **Rejected**: folders under every kind's heading, where one that holds two kinds would stand twice.
