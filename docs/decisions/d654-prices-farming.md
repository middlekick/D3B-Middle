# Prices, what to farm, and a planned stop (D654 to D657)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

*2026-12-29, at the owner's ask: see which resources are dear and what an hour brings by sub-area, from the character's stats.*

## D654: The average prices are kept a day at a time, and a run says where it was played

- The server gives its average prices to each character that connects (D651). `PriceBook` keeps the last list of each day,
  the database the last 30 days, so that a price is compared with that of the day before known.
- A run keeps the sub-area it spent the most time in (`RunRecord.SubAreaId`). The runs before it have none, and measure nothing.

## D655: A tab shows the items' prices, and the kamas an hour of each sub-area, measured or estimated

- **Items**: the dearest first or the biggest rises, with the profession that gathers it or the monster most likely to drop
  it. A drop under 3 %, or one that asks something (a season, a quest), is not counted on.
- **Measured**: what the character's own runs brought there, loot at today's average prices and kamas, over their length, ten
  minutes at least.
- **Estimated** (`FarmEstimator`), where nothing was measured: what groups of four of its monsters drop on average with the
  character's prospecting, over the turns the AI gives itself to win (`GroupJudge`), 13 seconds each, and 11 between fights.
  A sub-area whose monsters would win is left out, bosses, archmonsters and quests' monsters too. On the owner's Cra: 153
  sub-areas in 0.7 seconds; 414,000 kamas an hour estimated at the Rives iridescentes for 636,000 measured, 441,000 at the
  Cloaque d'Amakna for 140,000. An order of magnitude: the tab says so.
- **Season**: sub-areas open a few weeks a year are hidden unless asked for, and four monsters met then only are left out.
  The lists are written by hand, since the client says nothing of it.
- **Rejected**: a site's prices or drops, data the host cannot check; the houses' own prices, one request an item.

## D656: The statistics say what each session is worth, against the last one alike

- Its loot at the average prices and the kamas won, by hour from five minutes on, and the three items that brought the most.
- It is compared with the last session of the same name by the same character, both at today's prices: what changed is the
  farming, not the market. The resources are listed by what they are worth.

## D657: A stop is planned in the app, each character's fight finished first

- At its hour, a character out of a fight stops at once, one in a fight when it is over, and at the latest 20 minutes later.
  The bot's pause is not used: it would leave the fight unplayed.
- The computer is then shut down if asked, by Windows' own command, which leaves a minute to cancel it. The app must stay open.
