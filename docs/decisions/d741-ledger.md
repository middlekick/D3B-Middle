# Every kama is counted once, and what nothing explains is said (D741 to D745)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D741: A ledger notes what moved each purse

*2026-12-31.*

- `KamasLearner` watches the game's messages, whoever plays, and writes one `KamasOperation` for each change of a purse, with its cause: fight, quest, reward, sale, purchase, sale tax, travel, NPC, exchange, bank or chest.
- **Measured on 51 captures**: a purse's change comes with `KamasUpdateEvent` or `InventoryContentEvent`, its cause just before it, or a text just after. Text 65 is a lot sold (kamas, item, item, quantity), paid to the bank; text 252 a purchase confirmed; text 45 kamas gained. A fight's kamas do not come as it ends: the purse shows them at its next change, so they are counted at `FightEndEvent` and expected from then on.
- Replayed whole: 12,000 operations, no purse wrong, one change unexplained.
- What has no known cause is written as such, never given a likely one. What moved while D3B was away is told apart. An operation reckoned rather than read says « deduced ».
- Kept in the table `Operations`, a unique key each so that a write made twice counts once; the fights of a run are grouped by hour. `Purses` keeps the last purse known. An exchange between two known characters is a move, neither a gain nor a loss.

## D742: The result and the profit are two figures

*2026-12-31.*

- **The result**, over a period: kamas received less kamas spent, from the ledger. Moves to the bank or between one's own characters, the first purse seen and what nothing explains are out of it.
- **The estimated profit**, of a session: its fights, quests and rewards, less its taxes and travels (`RunRecord.Received`, `Costs`), with its loot at the prices of its end. A sale is not added to the session it happens in: it pays what was farmed before. A purchase is no cost: what it bought is held.
- They are never added. A period begun before the ledger says since when it is kept.
- Consumables, keys and stones used move no kamas: their purchase is in the ledger, their use is not counted.

## D743: The statistics' filters fold in one menu

*2026-12-31.*

- Yesterday, 30 days, this month and chosen days beside today, 7 days and all; server, team, profile, activity, zone, profession and resource. A filter with a single choice does not show.
- A filter of sessions leaves out the operations of no session. The team is who led the group (`RunRecord.LeaderId`), known from this version on.

## D744: A purchase cut before its answer is counted until proved otherwise

*2026-12-31.*

- **The bug**: a buy profile counted a lot once the answer came. Cut between the request and the answer, it bought the same lot again, past its cap.
- `AuctionBuyer.Expect` counts the lot before asking. After a cut, `SettleAsync` waits for the purse and the bags, and takes it back only when both prove it was not bought. When they do not agree, it stays counted and a warning says so: buying less is better than twice.

## D745: The export is a CSV file

*2026-12-31.*

- What the page counts, sessions or operations, for any spreadsheet: no library. UTF-8 with its mark, semicolons, dates and numbers written plain, and a name that begins as a formula made a text.
- The app says before that the file holds the characters' names and kamas.
