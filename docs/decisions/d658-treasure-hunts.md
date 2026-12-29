# The treasure hunts (D658 to D661)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

*2026-12-29, at the owner's ask: automate the treasure hunts, from one they did by hand, captured the same day.*

## D658: The server says the whole hunt each time, and mapping format 35 reads it

- Read in one classic hunt of four stages, 11 flags and a chest: ten messages and three enums (`treasurehunts.proto`), and the Phorreur, an
  actor of its own kind (`RoleplayActor.phorreur`), pinned for 3.8.4.9. `CharacterState.Hunt` and `Phorreurs` hold them.
- **Never sent**: the two other requests of the hunt's window, taken for a flag's removal and the giving up, not measured.
- **Assumed**: a stage dug with a wrong flag costs a try and keeps its flags. The capture holds none.

## D659: A clue is found by what the client draws on its maps, no site asked

- The client names its 179 clues and draws them, and says nowhere which picture is which. Pack format 21 keeps the names
  (`treasurehunts/clues`) and the graphics each map is drawn with, those of 2 to 1,500 maps (`maps/drawings`); `ClueDrawings`
  pairs 139 clues with theirs, by hand, each name read against the client's pictures. 40 were recognized on no picture, or on two.
- **A map draws its neighbours' edges too**: 1,204 by 860 around its middle, what lies beyond is in its margins and left out. With it
  in, a candle was found one map before the one flagged.
- **Straight ahead**, by the maps' coordinates in the same world, ten at most, not by the client's neighbours: a way may cross to
  another family of maps. On the hunt captured, the first map drawn with the clue is the one flagged, 10 times out of 10.
- **Rejected**: a site's list of the clues' places, its licence and its data being nothing the host can check.

## D660: A clue the player finds is known there from then on

- `ClueLearner` reads every session's hunts, whoever flags: a stage that gives way to the next had all its flags right. `ClueBook`
  holds the clue and the map, the database keeps them.
- It finds the clue again on that map alone. Working out its graphic from several maps is left for when enough are kept.

## D661: The activity takes, flags, digs and fights, and asks for what it does not know

- **Taken** from the Treasure Chest, 484993 on map 128452097. It offers no use before the daily quest 2539 is started with the NPC
  2345: the bot asks it once a hunt, and stops when neither offers anything. Whether a second hunt can be taken the same day is not measured.
- **A Phorreur** is drawn nowhere: the maps ahead are walked one by one until it is there.
- **The player is asked**, with the name, the direction and the map, for a clue whose graphic is not known or found nowhere ahead.
  The bot goes on from the flag they put.
- **After a dig in vain** the bot puts no flag of that stage any more, and digs again only once the flags changed.
- **The chest**: food or rest up to a share of life, the AI's fight, walked back to after a defeat while tries are left. The chest won
  is opened, which finishes the quest.
- Tested on the fake game only, and its clues against the hunt captured.
