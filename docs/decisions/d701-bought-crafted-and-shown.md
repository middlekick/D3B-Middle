# Bought, crafted, and the quests that ask for it (D701 to D705)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D701: The purchase and the craft are named from the public protocol, and measured

*2026-12-30, the owner's ask: buy and craft, no message invented.*

- **Names** from github.com/AerafalDev/Dofus-Protocol (MIT), the same build's, each checked on the owner's captures: 52 purchases by hand,
  50 accepted and 2 refused, and 5 crafts, all succeeded. The numbers are in client-game.md. Mapping format 40, ten messages more.
- **A refusal is an answer**: the offer went or its price moved. It is said, the row read again and another lot chosen; a second refusal leaves the item.
- **Not measured, not done**: a second recipe in one opening of a workshop, so it is left and opened again for each craft; ingredients taken
  from the bank by the workshop itself, so they are carried in the bags.

## D702: Nothing is spent unless the profile says so, item by item and run by run

*2026-12-30, the owner's rule for every version of this work.*

- `PurchaseSettings`, one base for buying, crafting and the quests: `AllowPurchases`, off by default, a budget for the run, 100,000 kamas by
  default, and the most an object is paid, 120% of its average price unless a price is given for it.
- **Off is a dry run**: the rows are read, what would be bought is reported, no purchase is sent. Neither is one of an item with no average and no price
  given: nothing says what it is worth.
- `AuctionBuyer` holds the one count of what was spent, shared by a craft and its ingredients' crafts, and by a quest and its supplies.
- The lots of 1, 10, 100 and 1,000 are compared by the price of one object; a larger lot than needed is taken only when it costs less whole.
- `BuyActivity`, "Buy in the auction houses", a list of items and amounts.
- **Rejected**: one budget for the project, which hides which profile spends.

## D703: A workshop is found by its hint or on the map a step names

*2026-12-30.*

- The pack's recipes say their skill (format 24). `WorkshopDirectory` leads to the map of a workshop's hint, then behind its door, two rooms at most.
- What a session showed, whoever played it, goes first: a workshop seen is known.
- **Known limit**: the crafts of no profession have no hint. Their workshop is known once seen, or by the map the quest's step names.

## D704: A craft plans its ingredients, the cheapest or the fastest way

*2026-12-30, the owner's ask.*

- `CraftPlanner` orders, for each ingredient lacking after the bags and the bank, the ways allowed: harvested, crafted by the character's professions, bought,
  fought for. "The cheapest" puts what costs no kamas first, "the fastest" the purchase. Fighting is off by default.
- A way that fails, or gives nothing for the minutes chosen, is left for the next; none left, the item is set aside with its reason, and the
  others go on. The profession and its level are checked before anything is gathered.
- The harvest and the fights are those of D3B's own activities, run inside. `CraftMeans` holds what they need.
- **Rejected**: comparing the time of a harvest and the price of an ingredient in one figure: no measure of the first by resource yet.

## D705: A quest buys, crafts, gathers, and does again what it was shown

*2026-12-30, the owner's ask. Supersedes D645 for the craft, which left a quest manual, and completes D649 and D664.*

- A craft a step asks for is done on the map it names. What a step or a dungeon's key lacks is taken from the bank, harvested, crafted, bought when the
  profile allows it, then fought for.
- **"I'll show you"** keeps every act of the step the player does, 30 at most: the elements, the talks and their replies, the items used, each on its map. The bot
  does them again in order. It is kept with the lessons of D664, whose last act alone was known.
- **A step with no place** is tried where the other steps of the same stage are, six maps at most: 329 of the 376 fights without a place, and all
  70 NPCs to see, have one.
- **Counted** on the 1,330 quests but the Almanax's and the notices, by the same tool before and after:

  | | Automatic | Partial | Manual |
  |---|---|---|---|
  | Without the guide, before | 208 | 327 | 795 |
  | Without the guide, after | 208 | 893 | 229 |
  | With the guide, before | 208 | 1,067 | 55 |
  | With the guide, after | 208 | 1,119 | 3 |

  "Partial" says the bot has a lead for every step and tries it, not that it finishes the quest: only the game will tell. The three left ask for souls.
- **A quest not offered says why**, read from its criterion: the season, the alignment, the hour, a profession, an object.
- **Known limit**: no table of the client says which step is a riddle, needs several players or is a choice for good. The bot stops there, shows
  the game's sentence and offers to be shown.
