# The archmonsters, the Dofus Ocre and the achievements in dungeons (D709 to D714)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D709: A captured soul is read from its item, and an old stone from what it holds

*2026-12-30, the owner's ask: know which archmonsters are held, missing, given, or out of the quest.*

- **Measured** in the client 3.8.4.9: 306 items of type 328 for the archmonsters and 97 of type 327 for guardians, each with effect 4058 whose value is the monster, eleven of
  them with several, for guardians beaten together. The
  older filled stones (7010, 10417, 10418) name each monster by an effect of their own on the stack.
- Pack format 25 keeps those lines (`ItemLineCatalog.SoulEffect`); mapping format 41 adds `ObjectSoul`, its monster only: its grade has no counterpart sure enough.
- `SoulHarvest` (`D3B.Bot.Archmonsters`) holds what quest 439, "L'éternelle moisson", asks for: 51 guardians in three steps, 286 archmonsters in
  fifteen, then a talk. 20 archmonsters are out of it. A soul is given when its step is past, or its objective of the present step met; the bags and the bank
  as last read say the rest.
- **Known limit**: the server names the quest without its step until the details are asked for. The tab says so; a run asks.

## D710: An activity gathers what the Dofus Ocre lacks, dungeons first, and never wanders

*2026-12-30, the owner's ask.*

- `OcreActivity` runs the existing activities rather than new ones: a `DungeonActivity` for each guardian, a `FightActivity` for each zone, a `CraftActivity` to
  buy. It chooses the next, has the stone and the key they need, and says which groups are for it (`FightActivity.Takes`).
- **Dungeons**: the lowest advised level first. A stone for the boss's highest level is required before the door. Two tries by default for a soul that did not come or
  a loss, then the dungeon is left.
- **Archmonsters**: the zones gone through least first, then one a missing archmonster was seen in within 20 minutes, then the most missing for the fewest
  maps. Only groups holding one sought are attacked, no monster more than 20 levels above the character by default, a stone carried that captures the group.
- **Sightings**: any session's map that shows an archmonster is noted with its place and time, and kept in the database.
- **Left with its reason**, once, in the journal and on the card: a level, a key, a stone, a group too high, a group that beat the character. The run ends when
  nothing is left it may do.
- **Spending** is off by default: stones and keys come from the bags, then the bank; bought only as the profile allows (D702).
- **Not measured**: how long an archmonster takes to come back. A zone is gone through again after the others.

## D711: An archmonster met in passing is captured with a stone carried

*2026-12-30, the owner's ask.*

- A hunt or a harvest that captures souls stops for a group holding an archmonster its list does not name, when a stone carried captures it. Without a stone it
  goes on: a kill brings nothing. The group's size and the odds of winning still count.

## D712: The last blow waits for the capture

*2026-12-30, the owner's most insistent point: never kill the archmonster before the state is on.*

- The capture is cast on the turn before the fight is expected to end (D682). A turn that would end the fight without it, for lack of action points
  or because a blow struck harder than foreseen, now spares the enemy with the most life and ends.
- **Bounded**: three turns at most, only above half of the character's life, only with a stone worn and the spell known. Past that, the fight is won without the soul.
- **Checked**: the test that has a blow strike twice as hard fails without the hold, the archmonster killed.

## D713: The achievements' hunt runs the dungeons that hold what no other place does

*2026-12-30, the owner's ask.*

- **Measured**: of 775 monsters the achievements ask for, 112, in 89 achievements, live in dungeons only; 124 dungeons hold them all.
- Once no missing monster is left outside, `AchievementDungeons` runs the dungeon that counts for the most missing achievements, then the next. Each is run
  once: the server is asked again what is met. A lost fight, a level or a key lacking leaves it, and the journal says why.
- `AchievementDungeons`, a setting of the hunt, on by default: a run without a key spends nothing.

## D714: The archmonsters have their tab, and the seeking fairy waits for a measure

*2026-12-30, the owner's ask.*

- The tab lists the archmonsters and the guardians: standing, level, whose archmonster it is, zones or dungeon, step, quantity, last seen; filters by
  missing, present step, level, name or zone; a count for each step. Its buttons seek one, those ticked, the missing, or all the Ocre lacks.
- **The fairy**: item 32183, "Fée à tête chercheuse d'archimonstres", type 74, level 1, no weight, no criterion, effect 4031, about 4,400 kamas on average. Its description:
  it explodes in the sky to show where an archmonster is, if it finds one. What the server answers was never captured: the option shows greyed out with that
  reason rather than guess a message.
- **To measure**: one fairy used in a zone with D3B connected, noting what the game shows.
