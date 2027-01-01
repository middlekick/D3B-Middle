# Results asked for, and the ways to them (D824 to D825)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D824: A result asked for is played as a list of steps made for one start

*2027-01-01.*

- Five kinds: so many of an item in the bank, so many of one wherever it is, a sum of kamas, a level, a profession's level.
- `TargetSteps` writes the same `BehaviorSequence` as the owner's lists: what brings it, repeated until a condition holds, then the bank for a stock. The run stops by itself at the right number, its fight finished first. No new activity, and nothing written in the project.
- Two steps were missing and serve the owner's lists too: a condition that counts the bank with the bags (`owned.atLeast`), as the bank was last read, and a step that puts items in the bank.
- What buys, a purchase or a craft, is played once and never repeated: each pass would have its whole budget again. The amount is 0 when the result is made, and the general limits stay above it.
- Taken up again, it is reckoned from what the character has by then: no place is kept, so none can be wrong.
- The amount may be protected by a rule of the stock, made and removed with the result. A rule the owner had for that item is left as it is, and the result says it has none of its own.
- The results are kept with the app's preferences, by character.

## D825: The way advised says its time as a range, and how far it is borne out

*2027-01-01.*

- The ways of an item: harvest, fight, craft, buy. Of a sum, a level or a profession: the owner's profiles whose sessions brought some, by what they brought an hour, then the plain hunt or harvest.
- What costs nothing comes first, then the shortest. Three ways at most, buying always the last of them.
- Measured, the time goes from the best session's pace to the worst's; one session alone says from half to twice. A session of fights says nothing of a harvest. Never measured, it is the calculation of D812, and says so.
- The server's messages D3B reads do not give the character's experience: the time of a level is said unknown.
- A sum counts the purse alone: loot counts once sold. Without a profile that brought kamas, the result says it is impossible for now, and why.
