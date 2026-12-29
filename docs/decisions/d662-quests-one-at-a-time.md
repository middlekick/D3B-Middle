# The quests, one at a time and with a guide (D662 to D666)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

*2026-12-29, at the owner's ask: the bot took several quests and finished none. They asked for one quest at a time, as many automated as
can be, a site's guide read where the game says nothing, the dungeons played, and the wanted notices chosen one by one.*

## D662: One quest is finished before another is taken, and a blocked one waits for the player

- First the chosen quests already under way, then a queue: each target behind those it asks for, its chain done before the next target.
  The one exception is a quest that opens only while another is under way (D648). Nothing is taken in passing any more, but the ticked
  notices of one board when the profile says so.
- **Before it is taken**, a quest has a lead for its start and each step: the pack's, a lesson's (D664), a dungeon's or the guide's
  (D663). Those without are left, unless the profile accepts to be asked for help (`StartUnled`, off; it replaces `StartPartial`,
  whose stored value is ignored).
- **Blocked**, the bot waits by default, and takes the quest up again as soon as its step or its objectives change, or what lacked is in
  the bags. Set to go on instead, it leaves one blocked quest open at most. The journal says each quest set aside and why.
- `QuestActivity.Agenda` says the quest, its step, those that follow and those blocked; `Retry`, `WaitFor` and `Pass` are what the
  player answers from the tab.
- **Rejected**: taking by zone what shares a road, quicker and what the owner complained of.

## D663: The guide's page says where a step without a place is met, and the server alone says it is

- Of the pack's 1,330 quests, the Almanax's and the notices left out, 795 had a step or a start without a lead, a dungeon's boss counted
  as one. With the guide 55 are left: 52 ask for a craft and 3 for souls. A lead is a place to try, not a promise that the bot ends it.
- **"Dofus pour les Noobs"**, the owner's choice. `QuestGuide` finds the page by the quest's name in the site's index, reads it when the
  quest is played, from the player's computer, six seconds between two requests, kept thirty days there, under a client name that says
  nothing of them. Its `robots.txt` allows it and its footer forbids reproduction: nothing of the site is in the repository, a
  release or a pack, and the tab links to the page. A setting turns it off.
- `GuidePage` keeps the positions in order, the NPCs named by each and the items to bring, nothing else. A position gives the maps its NPCs
  are known on, then those under the sky, then the rooms sharing it, 25 at most: 267 share the origin.
- The bot goes to each from where the step before was met, talks to the NPCs named first and tries the elements, for 40 journeys at
  most. **It never supposes a step met**: the server's objective says it.
- **A quest's own monster**, in 268 quests, lives nowhere the client says: the bot goes where the guide leads, attacks its group there, or
  talks to whoever sends it.
- **A dungeon's boss** launches the dungeon's activity, its key fetched or waited for. Two defeats set the quest aside.
- **Not done**: crafts, souls to bring, and anything bought in the auction houses.

## D664: A step the player does is learned by watching

- Measured in the captures: `QuestObjectiveMetEvent` follows the reply or the use that met the objective at once. `QuestLearner`, an
  observer of every session, keeps with the objective the map, the NPC and its replies or the element used within three seconds
  before. What a fight, a craft or the Almanax met teaches nothing.
- The last lesson of an objective wins. The bot's own steps teach too, so that a quest done with the guide needs it no more on the
  next character. The database keeps them (table `QuestLessons`).
- **Rejected**: recording the whole way, the bot's own journeys finding it.

## D665: The notices are chosen one by one, and a board is learned as one of its notices is accepted

- Of the 82 notices, 47 hang where a capture showed it (D645). The document an element opens does not name its quest: the request that
  accepts it does, so a notice is learned then, from any session, not as it is only read. Table `WantedNotices`.
- The wanted mode takes the notices ticked, all of them when none is; one at a time, or a board's together (`TakeTogether`). A prey is
  sought 45 minutes, `HuntMinutes` says otherwise.

## D666: The tab says what is played, what comes next and what is stuck

- Above the lists, while the character plays quests: the quest, its step, what the bot does, the guide's link and what it says to bring.
  On the left the quests stuck, each with its reason and its buttons, then those that follow.
- A quest says who finishes it: the bot, the bot with the guide, the bot trying, or the player. Its row opens on its steps, read as it
  opens. The notices have their own list, filed by board, with their monster and where it lives.
- The courses tick a category whole: Incarnam, Astrub, the two alignments, Frigost. One of the game's own, not a list of ours to keep.
