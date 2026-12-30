# The zones that were missing, and the loops that bring the most (D706 to D708)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D706: A sub-area hidden under another is found by its name, and one no way leads to says why

*2026-12-30, the owner's ask: every sub-area of the client visible, selectable and usable.*

- **Counted** on the 590 sub-areas of the client 3.8.4.9: 248 are clicked on the map; 52 were reached by a zaap's ways but lay under another sub-area's
  squares, mines, crypts, Otomai's tree, 27 of them with monsters and 7 with resources; 101 have maps in the world graph and no way from a zaap, their
  entrance being an NPC, a quest or an object; 157 have no map in it, 145 of them dungeons and expeditions; 31 have no map at all; 1 is placed nowhere.
- `SubAreaAccess` (`D3B.Engine.World`) tells the three apart, from every zaap and NPC's way. The zone's contents have a search by name that says it.
- **Four causes corrected.** The mark of a square holding several maps did nothing for a zone: it opens the list of its floors and insides, ticked one by one.
  Painting took the first map of a square even when the graph lacks it: 126 squares, 36 of which hold another. The resources of an
  inside, on no world map, never showed: they show where it is entered. The square said one sub-area only: it names the others.
- **`Insides`**, a setting of the hunt, off by default: fights in the caves and floors of a sub-area too, which D388 leaves out.
- **Known limit**: the 101 are played once the character is in them; the bot does not enter them alone.

## D707: The best loop for the resources asked for is reckoned, compared, and corrected by the runs

*2026-12-30, the owner's ask.*

- **Measured** on the owner's 2,853 harvests: 3 s a cut, 1.1 s until the next on the map, 3.7 s a map crossed (median of 2,420), 5 resources a
  cut. The time of its long run is reckoned at 94%, of a short one at 104%.
- `HarvestCircuits` (`D3B.Bot.Harvesting`): from the ten richest neighbourhoods, a loop takes in the map worth the most for the time it adds, 80 at most, and
  keeps the best of its sizes. An element grown back in part when the lap ends counts for that part, by what the host learned of its regrowth, else 7.5 min.
- **Counted**: what each map gives, the regrowth, the travel, the profession's level, the character's level and subscription, the average prices, and the ways to the
  bank by the pods. The nearest zaap is said.
- **The former way**, the automatic place gone through to the nearest map each time, is reckoned by the same rule, shown beside, and is
  one of the starts: the loop is never worse by the reckoning.
- **Corrected** by the runs whose loot was mostly those resources, each against its own way of going about: a quarter of an hour played weighs as
  much as the reckoning.
- The loop becomes a zone that keeps its order (`ZoneAsset.Loop`), and a harvest's profile. The harvest goes to the next of its maps ready, and
  passes over one no way leads to.
- **Known limits**: which monsters attack is not in the client's data (D599): the sub-areas above the character's level are left out, and the fights count
  only through the runs. Other players are not counted. A resource no bot ever came across is on no map: it is said.
- **Rejected**: an exact search, for a gain below what the prices move in a day.

## D708: A route is put in a shorter order when asked

*2026-12-30, the owner's ask.*

- `LoopOrder` (`D3B.Engine.World`): the nearest stop first, then stops moved and stretches turned while that shortens it, with the distances of
  each way, never longer than the order given. The loops of D707 use it too.
- "Shorten the course" in a route's details keeps each step's actions, says the map changes before and after, and is undone like any change. A route that is not a loop
  keeps its first and last steps.
- **Rejected**: doing it unasked: an order may be the player's on purpose.
