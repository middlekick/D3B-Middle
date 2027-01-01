# Runes put: goals by line, their real cost, and the coefficients (D814 to D818)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D814: Each line has its own goal, and a model fills them all

*2027-01-01.*

- A model (60, 80, 95 or 100% of the roll) sets every line's goal; typing one, leaving a line or starring it makes them the owner's own, kept for every item of that kind until a model is chosen again.
- The lines starred come first, then the heaviest. `RuneBook.PlanOf` takes the goals instead of one share.
- An over is a goal above the line's most, an exo one on a line the item never has: both only when asked for, and both put first. Their odds are not known, and the app says so rather than give one.

## D815: A rune put is read from the workshop's answer, and costs what it was paid

*2027-01-01.*

- `RuneLearner` follows the bags: an answer with an item already held, in a smithmagic workshop, is one rune, of the last kind that left the bags. A refusal is none, nor is a craft. An item never seen before is logged, and not noted: its lines before are not known.
- Each keeps the lines before and after, so that what it gave or took is a fact rather than the workshop's word. Kept in the database, by the item's own id on its server.
- The cost is the average paid for that rune when it was bought through D3B, else its price that day, so that the total is that of the runes used.
- The crafted item's place in the answer was measured on crafts (mapping format 48). No capture holds a rune put: to be confirmed in game (M-13).

## D816: A budget by item warns before it is gone over

*2027-01-01.*

- Kept by server and item. What is left is said beside it, and a toast tells once, tab open or not, that one more rune like the last would go over it.
- D3B puts no rune by itself (F-09): the budget warns and stops nothing.

## D817: The pool is not shown until a rune put in game has told it

*2027-01-01.*

- The answer's pool and power are known by their public names only; they are kept with each rune, and read nowhere else.
- The page says that the pool is not shown, rather than work one out from the weights.

## D818: A coefficient older than a week is shown, and no longer counted on

*2027-01-01.*

- Each item crushed on the server moves it. Past 7 days it keeps its place on the row with its age, but the rankings and the field go by 100% as for one never read. A missing coefficient is never guessed.
- The curve shows from two readings, and says where it goes from three: more than 10% off the average before it.
- The items are filtered by the profession that crafts them, and ranked by gain over cost too. Whether one pays now takes the auction house's tax off, as the gain shown beside it did.
