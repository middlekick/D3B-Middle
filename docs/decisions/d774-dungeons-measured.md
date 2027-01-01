# The dungeons as they are measured (D774 to D777)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D774: Each try at a dungeon is written as it goes

*2027-01-01.*

- A session said how many dungeons were done, not which, nor where one stopped. A try is now a record of its own: the dungeon, the rooms, the fights, what they gave, the keys and stones it took, the souls captured, the achievements, how it ended and why.
- It is written again at the door, at each room and at each fight, so that a cut leaves a try not ended instead of nothing. A character found in a room within two hours goes on with the try it left open there.
- `DungeonDiary` writes it for every dungeon activity, those a quest, an achievement or the Ochre's hunt runs included. The key is counted at the most seen gone: a dungeon that gives one back does not hide the one it took.
- The table is `DungeonPasses`. Nothing before test 37 is rebuilt: the earlier sessions do not say their dungeons.

## D775: A simple way is one that was gone through

*2027-01-01.*

- The client's data does not tell a labyrinth from a row of rooms (D728). The way is what the last try that says something of it showed: simple (every room followed the last), with detours (a journey between two rooms failed), stuck (a door, a room or the exit not reached), unknown (never gone through).
- A lost fight says nothing of the way, nor does a try cut or taken up midway.
- Tofulailler and the Dragon Pig's labyrinth stay as they are: describing their real passages needs the owner to walk them once (M-05).

## D776: A dungeon's net is told, or what is missing to tell it

*2027-01-01.*

- The net of a try is the kamas and the items at today's average prices, less the keys and the stones, plus the filled stones at what the game told they sold for. Every try seen from the door counts, the lost ones included.
- Without the price of a key or a stone, or without a sale of the filled ones, the net is « unknown » and names what is missing; what is known without the captures is told beside.
- A filled stone's item does not say whose soul it holds: its sales count when one dungeon alone of that server filled some. The delay is from the capture to the first sale seen.

## D777: What an activity uses up is counted, and said as it runs out

*2027-01-01.*

- Food, keys, soul stones and nets: an activity lists what it uses up (`SuppliesOf`), the character's tab shows what is left and, once some was used, for about how long at that pace.
- An alert is given once, when the run brings one to its last use (the food: under ten). What was already short at the start is the start's check to say.
