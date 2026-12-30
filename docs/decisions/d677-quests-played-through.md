# The quests played through, ticked freely, and the capture's turn (D677 to D683)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D677: An objective is read in the game's words and in the guide's sentence that is about it

*2026-12-30, the owner's ask: the quests go round in circles, and are most of the game.*

- **Why.** The guide's page was a bag of positions tried in turn for every objective, which is the going round.
- `QuestReader` takes the names the objective's own text holds (monsters, items, NPCs), and matches the page's sentences to the
  objectives in order: a `QuestLead` says whom to fight, bring to or talk to, where, and which reply the guide quotes.
- **Measured** on 66 pages: the place of an objective comes first for 86% of the NPCs to see instead of 51%, 71% of the free ones
  instead of 53%, 92% of the items to bring instead of 71%. Read on the player's machine; nothing of the site is kept here.

## D678: A reply that acts is given once the others said nothing, and a talk goes on when the server opens another

- What the guide quotes first, then a fight when one is asked for, then the plain ones; a fight or a journey unasked only on a map
  known to be the objective's. What takes kamas or items unasked, never.
- The server shows a new NPC only to who comes in again: the character leaves the map and returns.

## D679: A dungeon's rooms are reached through the dungeon, and are no monster's lair

- About 150 dungeon sub-areas looked open though no way leads to their maps: the bot searched for one. A monster that lives only
  there is its dungeon's, and an objective in a room is played by a `DungeonActivity`.

## D680: An objective tried too early is tried again once the quest went on; one hunted for long is not

- One NPC may hold several objectives of a quest and stand on two maps: a reply that meets another one is taken, the talk begins
  anew after it, and the other map is tried. The objective begun goes first, then those where the character stands.
- **Measured** on a made-up server playing 157 quests of the client's data, whose NPCs answer as the pack says and whose doors lead
  where it says: 138 ended instead of 96, over 4,900 maps instead of 8,950. 13 to 15 have no way to their start and are not playable
  there. It shows the bot's choices, not what the real server asks beyond the pack.
- **Rejected**: keeping that server as a test, which needs the client's pack and the guide's pages, neither of them ours.

## D681: Every quest not finished may be ticked

- **Why.** At level 108 the boxes of 720 of the 1,330 quests were locked, by a level, a job or a quest before, and nothing said so
  by the box. Now only what is finished, the Almanax's and a notice of a board unknown stay locked; the count says how many of those ticked are not open yet.
- "Tick all" keeps to what the bot does by itself (`IsAdvised`). One ticked that asks for the player's help is taken as an agreement to help.
- The name ticks as the box does, and the rows are no longer drawn anew while nothing changed, which lost clicks.
- It replaces what D648 said of a closed quest's box.

## D682: The soul capture is cast when what the turn would leave is less than a third of a good turn

- It replaces D668's rule, two thirds of whose misses were casts too early, the state over as the fight ended.
- **When.** The turn's best plan leaves the enemies at most 0.3 of the most one turn took from them: this turn or the next ends the
  fight, the two the state covers.
- **Measured** on the owner's captures, 517 fights won: the state would be on at the end of 487 instead of 458, and of 91 of the 115 fights
  of three turns or more instead of 60. The cast's own 4 AP are not in that count, and no capture holds a soul taken.

## D683: A session's kamas an hour count its items at the average price

*2026-12-30, the owner's ask: a farm was judged by the fights' kamas alone.*

- The character's tab and the statistics show the fights' kamas, the items at the day's average price, and both together by hour. With
  no price known yet, the fights' kamas alone. An average price is not what a sale brings.
