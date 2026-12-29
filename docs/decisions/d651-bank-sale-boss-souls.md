# The bank sold too, the dearest lots first, and the bosses' souls (D651, D652)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). They complete the sale
of [D642](d642-auction-house.md) and the soul capture of [D565](d565-capture-gear.md).

## D651: The sale puts the dearest lots first, and may take what it sells out of the bank

*2026-12-29, at the owner's ask: the dearest items first, a filter, and the bank's items sold. Completes D642.*

- **The average prices**: the server lists them as the character enters the game, 9777 items in one message, 85 KB. The
  readable protocol gains `AveragePricesEvent`, pinned to `crdl` for 3.8.4.9: mapping format 34, 306 messages and 599 fields.
  Its second field, a list, is not read: its meaning is not measured. `CharacterState.AveragePrices` holds them.
- **The order**: what an item is worth to the sale is its largest lot at the average price, as a house takes 200 lots whatever
  their size. The dearest goes first. An item of no known average comes last.
- **The filters**: a least value of a lot, weighed at the average price before the house is asked, then at the lot's own price;
  and the most lots of one item a sale puts. Both are off at 0.
- **The bank**, off by default: the bot opens it, takes out the dearest lots its pods hold, sells them, and starts again. While
  the bank holds a dearer lot than the bags, the bags' cheaper ones wait. What a round could not sell goes back at the next
  opening, by what the bags held before. An item taken whole is never taken again, and one taken in part only once more of it
  was sold: a bank no price sells ends the sale. With no pods free, the bags are sold first, then the bank tried once more.
- **A dry run** reads the bank once, takes nothing out, and counts the 200 lots by itself, as no server says the house is full.
- **A full house** is said once, with the number of items left, rather than an item a line.
- **Rejected**: putting the bags in the bank first, which would bank the bread the profiles eat. Selling from the house's own
  bank tab: no capture shows its messages.
- **Left**: that tab, the haven bag's chest, a lot's new price, and collecting. Tested on the fake game; not seen in game.

## D652: A dungeon's profile may capture the boss's soul

*2026-12-29, at the owner's ask. Builds what D565 left to the dungeons.*

- **What it does**: with « Capturer les âmes des boss » on, off by default, the character wears before a room holding a boss the
  smallest stone it carries that suffices for the group's highest level, as the hunt does, and casts spell 413 on itself
  whenever the rules allow it. Carried stones stay out of the bank. Without a stone the dungeon goes on, and the card says so.
- **One rule for all**: `SoulCapture.HoldsSoul` holds for an archmonster or a boss, whose souls alone are captured since 3.5.
  The 146 bosses the 207 dungeons of the pack name all bear the client's boss flag. `WearSoulStoneAsync` is the harvest's own,
  moved where both use it.
- **Not measured**, as in D565: no fight with a stone worn, its casts, the stone spent and the soul received.
- **Rejected**: stopping the dungeons when the stones run out, asked by nobody; the warning says it.
