# The sales, the prices over time, and the prices out of the ordinary (D754 to D758)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D754: The game's own sales history fills in what D3B did not see

*2026-12-31.*

- The server sends the history of the sales (the last thousand entries, about a day or two in the capture) when the player opens it in the game. D3B reads it as it goes by and never asks for it: no request is added.
- An entry has no id of its own. It is matched one for one with the sales already in the ledger, by character's account, item, quantity, price and time: two sales alike stay two, and the history opened twice adds nothing.
- Nothing from before the ledger began is added: the kamas of then are in its opening.
- **An unsold lot** is an operation worth nothing, so that the ledger's sums stay true. The history has a kind for it, from the public protocol, never seen in a capture. A lot past its end, no longer listed and never told sold is noted as unsold too, said to be deduced.
- A lot put on sale, or a price shown, is never a sale: only what the server says was sold counts.

## D755: The prices read in the auction houses are kept over time

*2026-12-31.*

- One reading an hour for each item and server, a day for those older than 30 days, none past 90: enough for a day, a week and a month, and the database stays small.
- The curve is of one object, the cheapest of the lots read, beside the game's average. The table keeps the lot sizes apart.
- A reading ten times over or under the average is left out of the means: a trap, or a mistake. Few readings are said to be few.
- What was read before is not known: the history begins with this version.

## D756: A lot on sale gets an advice, and no price is changed

*2026-12-31.*

- The owner's choice (F-06): advice only. Changing a price costs the tax again, 2 %.
- To lower: a cheaper lot of the same size read within two days, by 5 % or more, once ours was on sale for a day. To wait: the same, too soon. Nothing is advised after a price under half the average, nor without a fresh reading.

## D757: A price out of the ordinary waits for the owner's answer

*2026-12-31.*

- A sale under half the average or over ten times it, and a purchase over three times what the item is usually worth, are left and asked about in the prices' page. The bot goes on with the rest: it never waits.
- An answer stands for a day, for the same item, size and server, and for a price at most a tenth worse than the one agreed to. It is not kept once D3B closes: the question comes again.
- A dry run asks nothing. The limits of the spending (D752) hold whatever the owner agrees to.

## D758: The prices' page shows the server chosen

*2026-12-31.*

- The items and the sales show the server chosen, by default the last one entered. The sub-areas stay on their character's.
- What was read before servers were told apart is a choice of its own, and no longer fills in the others' (it did in D720): two markets are never mixed. What others share still counts, on the server it was read on.
