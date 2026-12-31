# What never leaves, and what may be spent (D750 to D753)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D750: One guard tells how many of an item may leave

*2026-12-31.*

- `StockGuard` holds the owner's rules, and every way out asks it: the sale, the guild's chest (a deposit or a transfer), the crafts, what quests and offerings take, and the crushing suggested. No rule on an item: nothing changes.
- **The order is fixed** (the owner's plan, F-04): protected, then reserved, the first reservation first, then the least to keep, then what is free. A use takes its own reservations and what is free, never another's.
- What is held is counted on the whole server: the bags, the banks and the haven bags. The equipment, the lots on sale and the guild's chest are left out, and so is a place not seen for 7 days: when in doubt, more is kept.
- Moves between the owner's own places are no way out, nor is what the character uses to play: its keys, its bread and its potions.
- The « keep » of a sale's or a transfer's profile stays: the more careful of the two wins.

## D751: An activity that gets items keeps what it gets

*2026-12-31.*

- A craft or a quest that buys or harvests an item to be kept would do so until the whole of the rule was met. `StockAllowance` holds back what the rules held as the activity began: what it gets itself is its own.
- A bank just opened makes it reckon again: what was in it was not got by the activity.
- A protected ingredient is neither used nor bought: the recipe is left, the item named. A quest is set aside, and goes on once the item is released.

## D752: Nothing is spent until the owner says how much

*2026-12-31.*

- `SpendingGate` is over every profile's budget: kamas a day for all the bots, a session, and if wished a character. **The day and the session are 0 by default, so nothing is bought**; 200,000 and 100,000 are suggested (F-05).
- It counts purchases in the auction houses, the only ones the bots make. Zaaps and the sale's tax stay out: they are in the ledger.
- Today's purchases are read again from the ledger as D3B starts. The day turns at the local midnight.
- « Cut the spending » stops purchases at once and leaves the limits as they are; the status bar has it always in sight. An activity goes on without buying, and says why.

## D753: The rules are made where the items show

*2026-12-31.*

- The wealth's page has them: a lock on each item, protected alone or with its whole type, here, everywhere or for a character; a least to keep; a reservation for the crafts, the quests, a profile or the owner alone. Each has its date, and is released there.
- The search offers items not owned, so that they can be protected before they come.
- One table, `StockRules`, written whole at each change: the rules are few, their order is their id.
