# Where to play, and how far to believe it (D778 to D785)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D778: A session keeps what its time went to, and the settings it began with

*2027-01-01.*

- Every five seconds the recorder counts the character's state into a phase: fight, travel, bank and sales, work, wait, blocked. A hole of over a minute (the computer slept) counts as waiting.
- The run also keeps its profile's settings as they were at the start. Both are columns of `RunRecords` (migration `RunTimes`); a run of before test 38 has neither, and says so.

## D779: A place's figure is net, and by the hour

*2027-01-01.*

- What a place brought is the kamas received and the loot at today's average prices, less the kamas spent and the keys and stones its dungeon tries took, over the real hours played there.
- The experience, the jobs' experience, the items, the fights won and lost and a fight's length come from the same sessions. What no session tells stays out of the row: it is never shown as zero.

## D780: The trust in a figure is said, and a fragile one never ranks as it reads

*2027-01-01.*

- Fragile: under two hours, or fewer than two sessions of ten minutes. Reproduced: five hours and three sessions that agree. Fair: between the two. Without a session the figure is an estimate.
- A fragile figure is ranked near what was expected there, the more so as the time is short; the figure shown stays the one observed. Ten lucky minutes come first only if the estimate already said so, and then with their warning.

## D781: The estimates are corrected by what was observed

*2027-01-01.*

- Once three places were played enough, the estimates of the others are multiplied by the median of observed over estimated, kept between a half and one and a half. Under three, nothing is corrected, and the page says it.
- The details of a place show what was foreseen beside what was observed.

## D782: The player says what comes first: two aims at most

*2027-01-01.*

- Kamas, experience, a resource, a job, achievements or archmonsters, then a second one for as much. Two aims are ranked by the mean of each figure's share of the best place's, so that units never mix.
- The advice is one sentence written by rule: the place, what it gives, the hours, the sessions and the trust. No model writes it.

## D783: Two sessions stand side by side, with the settings they do not share

*2027-01-01.*

- Time, net, an hour's worth, experience, items, victories, a fight's length and the phases; then only the settings that differ. Under half an hour, or when the titles differ, a warning says that nothing can be concluded.

## D784: A chart sets a period beside as many days before

*2027-01-01.*

- Wealth, received, spent, experience, jobs and loot, a point a day; a session over midnight gives each day its part. The days before the first record are not drawn: unknown is not nothing.

## D785: A price that moves and a lot that waits are told, never acted on

*2027-01-01.*

- Of what the player holds only: today's or yesterday's average against the median of the up to seven days read before, once four days are read in all. Under it the page says that the readings are missing.
- A lot is said to wait after a number of days on sale. Both thresholds are the player's (20 % and 7 days at first), kept in the app's preferences. No price is changed (F-09).
