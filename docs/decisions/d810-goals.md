# Goals: one sheet for a quest, an achievement or a Dofus (D810 to D813)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D810: A quest or an achievement is a goal like a Dofus, on the same sheet

*2027-01-01.*

- `DofusPath` already walked any quest or quests' achievement given as what would give a Dofus; a monsters' achievement joins them, each of its monsters a step met in the open or in its dungeon. The Dofus' tab becomes Goals, and the quests' tab opens a row's sheet.
- Each step names the first that waits for it, so that the sheet draws a tree: what is done is folded, the way left open. Quests that wait for each other are walked once.
- What stops a step is said as something to do: the quest to finish first, the level, the first objective the bot does not do, in the quests' tab's own words.
- The goals followed are kept in the app's preferences, by kind and id. A reward of a quest or an achievement is not in the pack, and is said so until it is measured (M-09).

## D811: A step left to the player is kept until the server, or the player, says it is done

*2027-01-01.*

- Filed as the activity sets a quest aside, with the objective and the reason; left again, it keeps its first date. Kept in the database, for every character.
- The server's word closes it, whoever did it: the quest finished, or the objective no longer among those under way. A quest that repeats, such as the day's offering, is not proven by an older finish.
- "Go on" hands the quest back to the run that set it aside, or starts one for that quest alone when the character is free.

## D812: A goal's time is drawn from the bot's own steps, and said as an estimate until there are enough

*2027-01-01.*

- Each objective met is timed from the bot's first move for it, by kind: talk, place, fight, room, craft. A step interrupted, waited for or left to the player is not; nor is what is brought, which was looked for first.
- Five of a kind are needed: the middle one is the usual time, a quarter and three quarters of them its range. Before, the round figures stay, from half to twice them, marked as an estimate.
- The missing items gathered or dropped count too; those neither, whose time nothing tells, are counted and said.

## D813: Collections and common points are read from the goals' own ways

*2027-01-01.*

- Dofus, souls, mounts, monsters' and quests' achievements: what is had, the doubles, the cost and the time of all that is left as one way, where a quest two goals share counts once.
- An exchange of souls is shown between the player's own characters in game on the same server, and never made by the bot. The souls have no time: no capture was measured (M-08).
- In common: quests, dungeons and items at least two goals take, between the goals followed when there are two, else the Dofus left. Measured on the client's pack: 27 Dofus walked in 130 ms, 353 common points in 3 ms.
