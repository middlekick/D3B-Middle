# Each figure of the statistics is exact, or says what it lacks (D736 to D740)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D736: What is reckoned for a character takes its own server's prices

*2026-12-31.*

- D719 told the servers' prices apart, but everything reckoned took those of the last server entered: with two servers open, one's loot was valued at the other's.
- `PriceBook.For(server)` gives a `PriceSheet`, the same object until something is learned of its server. The character's comes from `CharacterState.ServerId`; a run keeps `ServerId`. The price page still shows the last server entered.
- A run kept before this one says no server: its character's, once that character is seen again. Until then it is valued at the prices that show, and says so.

## D737: A run's loot keeps the prices of its end

*2026-12-31.*

- **Before**: every session was valued at today's prices, so that last month's changed each morning.
- `RunRecord.Prices` holds the price of each of its items, written with the run: the last write is its end's. An item left out had no price: it is said, never counted as worthless.
- An old run takes its day's averages, kept for 30 days, once its server is known (`ArePricesRebuilt`); the averages kept before servers were told apart serve only while a single server is known. Else it is valued at today's prices. Each says which.
- Two sessions are still compared at the same prices, today's: the change tells what was farmed, not what the market did.

## D738: A run over midnight is shared between its days

*2026-12-31.*

- `RunRecord.Marks` notes what the run had brought as each hour begins, in the run's own row rather than a table: it is only ever read with it. `RunSlice` cuts a run by a period; without a mark within a minute of the cut, its figures are shared by the time and said estimated.
- A day begins at the clock's midnight, 23 or 25 hours apart when the clocks change. « 7 days » is seven days of the calendar, today among them, for the figures as for the chart.

## D739: A write reads the run it wrote, not the book

*2026-12-31.*

- Every write read every run again. `RunBook.LoadAsync(ids)` reads those written. On 2,920 made-up runs, a year of two characters: 24 ms rather than 228. The page lists the last 100 runs and counts them all: 167 ms for the whole year, 49 for a week.

## D740: Received, estimated and time are told apart

*2026-12-31.*

- « Kamas gained » added kamas received and loot at average prices. Two tiles now: received, and loot estimated with the count of items without a price. Their sum is only ever called the estimated gain.
- Time is real, two characters at once playing the same hour, with the time added up beside it. The gain an hour is the team's, with each character's beside it.
- A run whose loot went unrecorded (`IsLootUnknown`) counts for no rate, anywhere, and is counted in a line under the tiles with all that is estimated.
