# Smithmagic, reckoned before it is played (D670 to D672)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D670: The client holds what smithmagic is reckoned with, all but the odds

*2026-12-30, the owner's ask: learn the smithmagic jobs, and put runes for good lines with the weights reckoned. Measured on 3.8.4.9.*

- **The weight.** `effectPowerRate` is the players' weight of a point: 0.2 for vitality, 1 for strength, 3 for wisdom, 51 for
  range, 90 for a movement point, 100 for an action point. A line weighs its value times that, a penalty nothing.
- **The lines and the runes.** `possibleEffects` gives the least and the most of each line, and what a rune adds: 24,126 lines, of
  which 103 are the runes' (type 78). Pack format 22 keeps them (`ItemLineCatalog`), and the job of each type of item
  (`ItemType.SmithmagicJobId`), read from the smithmagic skills' `modifiableItemTypeIds`.
- **What the item has.** `ObjectItem.effects`, mapping format 37: an effect's id and its value. The other shapes (a soul, a
  signature, a date) are left out. An item with effect 2,825, "Transcendé", takes no rune any more.
- **The odds are the server's.** Nothing in the client says them, so D3B counts the runes as if each passed, and says so.

## D671: A tab says which runes to put, for good lines or for the job

*2026-12-30.*

- **Good lines.** Each line goes from its least to its most by the percentage chosen, 80 at first, and a line may be left as it is.
  The heaviest runes come first, since they take the most from the others when they fail, then the line furthest from its goal.
  A rune never goes above the goal: a line may miss less than its smallest rune.
- **The job's experience.** The rune with the most weight a kama that still fits below a line's most. Players say the experience
  grows with the weight and with the item's level near the job's; the amounts are not known.
- **Left out**: runes above the most and lines the item never has, which the tab shows and does not aim at.

## D672: Putting the runes waits for a capture of the workshop

*2026-12-30.*

- No capture shows a smithmagic workshop. The schema has a likely answer, `csoy`: an item, a state of three values that would be the
  pool's, a result of five. Which value says what, and the requests that put a rune and start, are not measured, and a wrong
  guess spends the player's runes.
- **To do** once a session holds one: the workshop opened, an item and a rune put, a success and a failure. Then the pool is
  followed from what each rune changed, and the activity plays the tab's plan.
