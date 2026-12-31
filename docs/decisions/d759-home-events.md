# The home page, the notifications, and what a version says of itself (D759 to D763)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D759: What happens to the characters is kept, and said once

*2026-12-31.*

- The end of an activity, a failure, a character still full, a disconnection, a pause, an unprovoked fight, a restart, what a start lacks, a price to confirm and a level are kept 90 days in the `Events` table, with the reason as data: its words follow the language.
- The same thing of the same character, activity and reason within 15 minutes of the last is the same event: counted, not said again. One that never stops is thus said once.
- A problem stays open until the owner settles it, or until the same activity ends well. A disconnection is settled by the return, a price to confirm by its answer.

## D760: The owner chooses which alerts show

*2026-12-31.*

- Each kind can be silenced: it stays in the list. Restarts are silent by default, since the activity goes on.
- An unprovoked fight is an event only for the activities that do not seek any: harvest, zaaps, transfers, auction houses, crafts.
- Nothing leaves the PC: an alert outside the window belongs to a later version (F-07).

## D761: The home page says first whether all is well

*2026-12-31.*

- One line, folded: the version, the game, the data, the profiles, the prices, the last backup and the errors. What is wrong comes first.
- D3B started without its launcher opens its usual folder, not the one of the owner's data: the line then names where they are. Nothing is moved or merged.
- At most three things to look at, then the characters, the day's figures and the launcher: the rest is a click away.

## D762: The favourite profiles and the last activity are prepared, never started, from the home page's chips

*2026-12-31.*

- A star keeps a profile in front; five of the last played follow. A chip opens the launcher, which checks before it starts.
- A card starts its last activity again at once, except those which spend kamas (buying, crafting): these only open the launcher.

## D763: A version says what of it was not seen in game

*2026-12-31.*

- `Updates/release.json`, in the three languages, holds the news, the known limits, what is still to be confirmed and what was seen to work. The page « This version » shows it, and a mark in the pages concerned.
- It is written by hand at each version: a test that passes is not something seen in game.
