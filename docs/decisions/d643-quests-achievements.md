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
