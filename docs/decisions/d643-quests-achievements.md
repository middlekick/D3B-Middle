# The quests and the monsters' achievements (D643 to D646)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D643: The pack holds the quests and the monsters' achievements, and the state follows them as the server says them

*2026-12-29, asked by the owner of this copy: the monsters' achievements, the wanted notices, the Almanax and the quests by zone.*

- **Pack format 19**: two entries. `quests/catalog` holds 1,802 quests in 38 categories, their 14,587 objectives, where they start
  and their start criteria; the events' quests are left out, the Almanax's aside. `achievements/catalog` holds the 158 achievements
  that ask for monsters beaten with a challenge won, 775 monsters; the others are read by nothing.
- **A notice's monster is found by its French name**, "On recherche" then the bounty's: 80 of 82. Neither table says it.
- **Mapping format 33**: nineteen messages, `achievements.proto` and `quests.proto`, and the actions of an NPC's replies. 304
  messages and 596 fields, audited without failure on the owner's captures ([client-game.md](../client-game.md), "The quests and
  the achievements").
- **The server marks the replies that matter.** A reply carries what choosing it does: 34 starts a quest, 30 meets objectives, 31
  finishes a step. Every start and end of a quest in four captures, and 42 of 43 objectives met by talking, followed a marked reply:
  no table of replies is needed.

## D644: A fight profile goes for the monsters the achievements still ask for

- **How.** `FightMode.Achievements`, a mode of the fight activity, so that its place, upkeep, bank and challenges are the hunt's own.
  `AchievementHunt` asks the server a category at a time, as the client's window does, and keeps the monsters of the objectives not
  met. The place chosen is where the most of them live, each counting as one, however far below the character. Only groups holding
  one are attacked.
- **What a fight met is the server's word alone**: the category is asked again after each win against a monster it asked for.
- **A challenge must be won.** A profile that plays for none plays then for all it can; the preset plays for all.
- **It ends** once nothing is missing, or once nothing missing lives where the profile lets it hunt at the character's level, saying
  how many are left: bosses, event and quest monsters.
- **Rejected**: an activity of its own, a second copy of the hunt.
- Tested on the fake game; the request seen once in the captures, for another category; not seen in game.

## D645: An activity does quests, the wanted notices first, and sets aside with its reason what it cannot do

*2026-12-29, the owner's « fait tout », after the study of the same day.*

- **How.** `QuestActivity`, one activity for the three kinds of quests, since they share all but where a quest comes from. A step
  does one thing for one objective: a journey, a talk, an element, a step of a hunt. The hunt is a `FightActivity` of its own, for
  the one monster in the sub-areas it lives in. An objective is met when the server says so.
- **The notices.** The client's table names no start for them. `WantedNotice` holds the 47 of the owner's tour of the five boards;
  33 more are on boards never visited. A notice is taken as the client words it: its element used, the quest asked for, the notice
  left. All those of a board are taken in one visit. The monster is then brought to the map its last objective names.
- **The replies.** The marked one (D643); else one that does nothing, each once; never one that does something else, as it may cost
  kamas or lead away.
- **What is asked for** is taken from the bags, then the bank; nothing is bought.
- **How much of a quest the bot does**, said by the profile editor beside its name: 214 quests automatic, 602 partial, 986 left to
  the player, of 1,802. Partial: an objective said by a text alone, where the bot goes to its map and tries its NPCs, then its
  elements that are neither doors nor a craft's. Left: crafts, souls, dungeons, a text without a place, a start unknown. A quest
  the character has already is gone on with whatever its kind, as far as the bot can.
- **It gives up**: four talks, three failed journeys, two fights lost, 45 minutes of a hunt. The reason stays on the activity's card.
- **Starts are judged** by the level and the quests finished and under way (`Qf`, `Qa`), answered nowhere else. What the bot does not
  know, such as an alignment, is tried last, and the game refuses.
- **Rejected.** A module for each kind; a table of replies learnt; the map's quest markers the server sends, decoded, not needed yet.
- Tested on the fake game; the notices' protocol measured on the owner's 47; no quest was done by the bot in game.

## D646: The Almanax's offering is the one the temple's keeper offers

- **How.** A mode of D645's activity. The keeper's marked reply names the day's quest: the client's calendar has movable days, and
  the server already knows which it is. The items come from the bags or the bank, or the offering is set aside, saying how many lack.
- **The altar.** The table gives most objectives the temple's coordinates alone, where 21 maps stand. The pack's atlas names four
  halls to a season, each with its altar: the bot tries the season's, then the others.
- **Not measured**: no capture holds an offering. The marks are supposed the same as the other quests', and the prayer the plain use
  of the altar's element.

## D647: A tab lists the achievements and the quests by zone and level, marks the finished ones and plays the ticked ones

*2026-12-29, asked by the owner of this copy: choose the monsters' achievements from 1 to 50, Astrub's quests, see which are done, and the quests' achievements.*

- **What.** A tab of the editor, "Quests and achievements", opened by the activity bar, the View menu and the palette. Three lists:
  the 158 monsters' achievements, the 1,802 quests, the 174 quests' achievements. On the left the zones, with how many are finished;
  above, bands of 50 levels, a search, the finished ones hidden, the automatic ones alone.
- **Finished** is what the server listed as the character entered the game, then each end it says. With no character in game
  nothing is marked, and the tab says why, rather than showing everything as left to do.
- **The ticks play at once, or make a profile.** At once: the given behavior with the ticked ones as its values, a `ProfileAsset`
  never written, through the bot's own start, so that a start refused says the same reason. A profile, to set the fights, the
  healing and the bank. The quests' achievements play the quests they still ask for.
- **What the bot does of each** is said beside it (D645): automatic, partial, manual. A manual one has no tick. An achievement is
  automatic when all it asks for is. For a monster that means living on an open map: one that does not is a dungeon's or an event's.
- **Pack format 20**: `achievements/quests`, the achievements that ask for quests finished, an objective any of several quests meets
  coming once for each; and the categories of both catalogs. The client writes them as criteria, `(Qf=n)` or `(Qf=a|Qf=b)`.
- **Rejected**: the lists of the profile editor made richer, since a profile says nothing of a character's progress; a view of the
  side bar, too narrow for the rows; a progress monster by monster, which the server gives only when asked, a category at a time.
- Drawn with the real pack and tested on the fake game; not seen in game.
