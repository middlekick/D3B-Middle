# The map's layers, its zones' color, and the routes' tools (D806 to D809)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D806: Six more layers, five things shown at most, and the choice is kept

*2027-01-01.*

- Monsters, archmonsters met, quests to begin, achievements left, NPCs and shut passages, each of its own color, over the points of interest and the harvested resources, which keep their menus' ticks.
- Five at once, the points of interest, the resources and the zones' color counted among them: past it, the boxes not ticked cannot be.
- A monster, a quest or an achievement stands once in the middle of its sub-area, since the pack places it no closer; an NPC or a shut passage stands on its map.
- The layers, the color and the points of interest are kept in the app's own preferences, and the next start finds them.
- Measured on the client's whole world: 1,094 marks told in under 300 ms once, a frame's layout under 2 ms.

## D807: A zone's color is the zones' page's own figure, and grey where nobody played

*2027-01-01.*

- The color reads the rows of Prices and farm, so that the map and the page can only give the same figure: kamas, experience, items, share of the time walking, share of the fights lost.
- A zone never played is grey whatever it is reckoned at, and stays out of the scale the played ones are judged on; its reckoned figure is said under the pointer, as reckoned.
- The fewer the hours, the paler: the trust is the page's own (D780).

## D808: A route is turned round only when each of its steps works the other way

*2027-01-01.*

- A step that takes a door or an NPC refuses, and so does a pair of steps no way leads back between; the message names the step. Nothing is changed by a refusal, and a reversal is undone as one change.
- A copy holds what the editor shows, saved or not. Two routes are compared by their walk alone: their map changes at 3.7 s each, the pace measured of the harvest circuits; what their actions take is unknown, and said so.

## D809: A passage shut to a character is shown where it stands, with its reason

*2027-01-01.*

- For each sub-area with monsters no way leads to, the first door or map whose criterion the character does not meet, as a journey would name it (`ShutWays`, D766), and the sub-areas behind it.
- Searched in the background from where the character stands: 3 s for the client's 462 sub-areas with monsters, asked when the layer is ticked.
- A sub-area no rule explains has no mark, rather than a reason guessed. The undergrounds observed (M-07) are still to be measured.
