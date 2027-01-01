# Status

Where the project stands, on one page. Read it first: it says what exists, what is not measured, what comes next and what is
owed. The reasons are in [the decisions](decisions/README.md), found through [decisions-index.md](decisions-index.md); the steps and
their sessions are in [roadmap.md](roadmap.md); how the code is built is in [architecture.md](architecture.md). Whoever closes
a session updates this page, the roadmap and the index.

As of 2026-12-31, after D735, on this copy's branch, `feat/ia-effets-par-classe`: D3B Middle, the owner's copy of D3B 1.6.0, for client
3.8.4.9. It is given out as « Test N » releases, 50 the last; the README names it. What follows is planned by the owner, version by version, up to Test 52.

## What exists

- **A bot that plays through the official client** (D23): the relay between the client and Ankama's servers, the readable
  protocol and its per-build mapping, the data pack extracted from the client (steps 1 to 3).
- **The run time** (step 4): one bot per character, walking, changing maps, using elements, banking, zaaps and the haven bag,
  activities, recovery.
- **Harvesting and the hunt** (steps 6 and 9): both choose their place by the character's levels and go through several
  sub-areas in turn (D391, D392); fights are played by one AI for every breed (D244), with the rules and effects of a fight
  measured on the owner's captures, and the AI's plans and fights replayed breed by breed (D463).
- **The desktop app as a studio** (step 7, up to 7d4, 7r2 and 7r3): dark, docked, seen as a game engine (D397: the world's map is the
  centre once a route or a zone is selected, with the characters, routes and zones on it, an Outliner and a Details panel; the studio opens on a home page, D406;
  an activity bar and one side bar since D513, the bottom panel and the Details hidden until needed, the protocol an advanced tool), the project's assets in files,
  behaviors and profiles as variants, the world's map drawn from the client's images, routes with their actions, a profile
  playing a list of routes and steps made in the app (D386), zones painted on the same map (D394), Undo and Redo in the route, the
  list of steps and the profile editors, and rows dragged or moved by the keys (D394). A route's steps are set in the Sequencer
  under the world (D413): a ruler of steps, a track a kind of action, a clip drawn across the steps it covers and stretched, moved,
  copied, deleted by the pointer or the keys, several steps selected at once, the Details setting a clip's values once for all its steps.
  The world's map also draws the client's own hints, zaaps, dungeons, workshops, banks and more, with a tick for each category (D414).
  A profile opens as an asset editor (D418): four categories, the rare settings folded under "Advanced · N changed" with an amber dot, the world's
  map beside the form to pick the zone or the sub-areas of its place.
- **Fighting for items** (D623 to D627): a fight profile's third mode names items and an amount of each; the hunt goes where
  the monsters drop the most of what the goals still lack, counts each goal in the bags and the bank, and stops once each is met.
  The editor marks an item no monster drops, or drops only under a condition D3B cannot check. Pack format 18 holds the drops.
- **Groups** (step 10, 10a and 10b): the party read from the server (D435); a follower plays "Follow", its master a
  character of the accounts page, and any profile leads: the master invites its followers and, before an action, waits for
  each on its map and in its party, whoever leads it, a party formed by hand kept (D471), the card saying whom for, five minutes at most but for one fighting or healing, then going on without it until it is back (D490); the followers keep the party and copy each of their master's
  walks as it comes, its exits too, each in its own haven bag as the master is in his (D437, D447), no two bots of the host
  walking to one cell at once, a door's cells taken in turn, and a follower never going round while its master is one map
  away (D456). In a fight (D440), a follower joins its master's by request, the
  master's fight is left to the party the server locks it to, never closed while followers are known and opened when the server
  kept it closed from the last (D471), a follower joining only once the server listed its master's fight open (D475), and
  the master says it is ready once its followers are placed.
  A group the game can follow, every account subscribed, every follower of level 10 or more and the master leading its
  party, turns the game's options on: the clients follow the master, the server joins its fights and sets them ready; the
  bot watches each follower, asks to follow again, takes it to its master's map itself after 10 s and joins a fight by
  request when the game did not (D476). Their clients' walks and map changes pause nothing, and each follower places itself
  and leaves its readiness to the server, its master's alone said (D477).
  Before acting the master waits for each follower's life over its profile's share, the follower eating or regenerating (D441).
  A member full takes the group to the bank, each follower gives the master what it carries by an exchange, and the master
  deposits it with its own loot in one opening (D442).
- **A versioned Claude Code setup** (D398): `.claude/` holds C# hooks that ask before a push or a `gh` write and refuse
  what the client produces, skills for C#, the studio's UI, tests, Git and the rest, and two agents. The hooks are tested in
  `tests/D3B.Hooks.Tests`; the write guard and the Git guard were seen refusing inside a session, the "ask" answers and the
  Stop hook's block not yet.
- **The transfer between the bank and the guild's chest** (D550 to D552): an activity, "Transfer between bank and guild chest",
  either way, moves everything the source holds or the items chosen by category (the inventory's tabs), type and item, but those
  left out, all or at most or all but N of each, in as many rounds as the character's pods need; a refusal of the destination is
  put back in the source, kept in the bags or stops it; a dry run says what would move. Taking out of a storage is one stack at a
  time by a negative move, the storage's stacks kept in the state (D551). A run stopped while carrying leaves the next one on the same connection to put that in first (D563). From the chest to the bank, the profile may empty the bags into the bank first (D564). An item the destination refuses for good, bound or of a type the tab refuses, stays left out of the character's next runs that way (D572).
- **The sale in the auction houses** (D642, D693): an activity sells in the seven houses, resources and consumables unless chosen otherwise, or chosen types and items, the
  largest lots first, each at the lowest price shown for its size and never under a share of the average price; a dry run says
  what would be sold. The dearest lots go first, those under a least value left out, and the profile may have the bank sold too,
  and the haven bag, from the house itself (D698).
- **The real prices** (D694): an activity reads the lowest price of every item in the auction houses, which then stands for the game's
  average in the prices' tab, the estimates and the balances, for seven days.
- **The profile's cards and the activities' colours** (D695, D696): the settings by topic, each card folded alone; one icon and one colour an
  activity on the profiles' page, the home page and the profile.
- **The bosses' souls** (D652): a dungeon's profile wears a carried soul stone before the boss's room and casts the capture, as the
  fight is one or two turns from its end (D682, measured on 517 fights, no soul seen taken).
- **What each map gives** (D653): the zone editor counts the resources of each map, seen or foretold, and keeps the maps of one.
- **Prices and farming** (D654 to D656): the average prices day by day, where each item comes from, the kamas an hour of each sub-area measured or estimated, and what each session is worth,
  its fights' kamas and its items apart (D697). The odds of a drop follow the prospecting as measured on 3,883 fights, and a fight for items says the time left (D700).
- **The treasure hunts** (D658 to D661): an activity takes a classic hunt, finds each clue by what the maps are drawn with, flags,
  digs, and has the AI beat the chest. It knows 139 of the 179 clues and asks the player for the others, whose places it keeps.
- **A planned stop** (D657): every character stopped after a while, its fight finished, then the computer shut down if asked.
- **The purchase and the craft** (D701 to D704): an activity buys a list of items at the lowest price of the seven houses, another crafts a list,
  its ingredients taken from the bags and the bank, harvested, crafted, bought or fought for. Spending is off by default, with the most an
  object is paid and a budget by run. The quests use both, and do again a step the player showed (D705).
- **The missing zones and the loops** (D706 to D708): every sub-area found by its name, with why no way leads to some; floors and mines ticked one by
  one; the best loop for the resources ticked on the map, beside the former way, made into an ordered zone and a profile; a route's order shortened.
- **Sets of results** (D829 to D831): an equipment or a collection read from a text, one budget, one start, and two equipments compared.
- **Ways compared, results shared, the day's list** (D826 to D828): the cheapest, the fastest and the balanced way, what was expected beside what came, equal parts between accounts, and five lines on the home page.
- **Results asked for** (D824, D825): so many of an item, a sum, a level or a profession's, the ways to it with their time as a range, and a run that stops by itself.
- **Comfort** (D819 to D823): three sizes of text, compact lists, full screen, tables sorted and arranged, back and forward, filters kept, a search over what the game holds, profiles given together and brought back to a version.
- **Runes put** (D814 to D818): a goal by line, overs and exos, the runes put on each item with their real cost, a budget that warns; the crushing coefficients' curve, by profession and by return.
- **Goals** (D810 to D813): a quest, an achievement or a Dofus on the same sheet, its steps as a tree; the collections; what several goals share; the steps left to the player, kept and taken up again; times measured by kind of step.
- **The map** (D806 to D809): six layers more, five at most and kept from a start to the next; the zones colored by the figures of Prices and farm; the passages shut to the character with their reason; a route reversed, copied, compared, and how long walking it takes.
- **Defeats and fight settings** (D803 to D805): the turn, the damage, the deaths, what stood and the spells not back, apart from what may explain it; each character's own placement, readiness, spectators and spells never cast, and whose each value is.
- **Teams** (D799 to D802): a leader, its followers and a profile, launched, paused and stopped together; each member looked at before leaving; who holds the team back, why and since when; the results by composition.
- **Plannings** (D792 to D798): lists of profiles with a longest time, an end and what a failure does, on the day's line; taken up where they were cut; who stops and when; the day's report; Windows' notifications, off by default.
- **Professions and crafts** (D786 to D791): the levels and the ways to the next, a craft's tree, its three strategies and what else the ingredients could bring, the shopping list, what lies idle, and the real cost of crushing.
- **Where to play** (D778 to D785): places ranked by what they bring net, with the trust in the figure, up to two aims and a written advice; the time of a session by phase; two sessions compared; charts of a period beside the one before; prices that move and lots that wait.
- **The dungeons as measured** (D774 to D777): each try kept with its rooms, costs, captures and the cause of its stop; the simple ways; the net or what is missing to tell it; what an activity uses up, and an alert as it runs out.
- **Fewer dead ends** (D764 to D773): out of a dungeon by the client's own way, a missing passage named, the same failure not tried a fourth time, an error's facts with a button to resume, the steps learnt to read again or to forget, and a sandbox beside the owner's data.
- **The home page and the notifications** (D759 to D763): whether all is well in a line, what to look at with its reason and an action, the day's figures, the favourite profiles; the events of 90 days, each said once; a page on what the version brings and what was not seen in game.
- **The sales** (D754 to D758): what was sold and what came back, filled in by the game's own history; the prices over a day, a week and a month; an advice on each lot on sale; the prices out of the ordinary left to the owner; a server chosen.
- **The guards** (D750 to D753): items protected, reserved or kept, asked by every way out; the kamas the bots may spend a day and a session, none by default, and the switch that cuts them.
- **The wealth** (D746 to D749): what each place holds, by account and server, the lots on sale, the search of an item anywhere, and each day's change, the prices' part told apart.
- **The ledger** (D741 to D745): each change of a purse with its cause, the result in kamas apart from the estimated profit, each purse checked, the statistics' filters, the CSV export, and no lot bought twice after a cut.
- **Fair statistics** (D736 to D740): each session valued at its own server's prices and at its end's, shared at midnight, real time beside the time added up, kamas received apart from the loot estimated, and what is not known said.
- **The backups** (D732): the database, the project, the settings and the shared prices in one archive a day, before each migration and on demand, put back from the settings; a damaged database or a later version's is left untouched.
- **The quests' blockages** (D725 to D729), from the owner's captures: a text opened is left, a finished quest does not come back, journeys take the ways quests open, cells that drop the character are remembered,
  and an objective is tried first where it is said to be.
- **The breeding** (D721 to D724): a tab with the mount wanted, its crossings down to the wild ones, the time and the cost, the mounts owned as they were read, what to do next and when; profiles to
  catch, craft and buy. Nothing is sent to a paddock.
- **Crushing remembered and prices shared** (D718 to D720): each crush noted with its coefficient, runes and real gain, the items to farm for their runes; prices kept by game server,
  given to another player and taken from others in a file, with no service.
- **The Dofus** (D715 to D717): a tab with each Dofus, its effect, how it is obtained and how far the character is; its quests in order, what they ask, the resources
  held and missing; one button that says the cost, the time and what stays by hand, then runs the quests left.
- **The archmonsters and the Dofus Ocre** (D709 to D714): a tab with what is held, missing and given; an activity that runs the guardians' dungeons, then
  tours the zones of the missing archmonsters; an archmonster captured in passing; the last blow held for the capture; the achievements' dungeons run.
- **The quests** (D645, D646): an activity takes the militias' wanted notices and hunts their monsters, gives the Almanax's offering
  of the day, or does the quests of the zones chosen; what it cannot do is set aside with its reason. The quests one asks for are done
  first (D648), and the items an NPC asks for are fought for where they drop (D649). One quest at a time, to its end (D662), a guide's page
  read for the steps the game does not place, a boss's dungeon played (D663), and what the player shows learned (D664), the notices'
  boards too (D665). Each objective is read in its words and the guide's sentence about it (D677), and tried again once the quest
  went on (D680): on a made-up server, 138 of 157 quests ended instead of 96. Not yet seen in game.
- **The monsters' achievements** (D644): a mode of the fights goes where most of the monsters the achievements still ask for live, and
  wins a challenge against each. What another character of the account did is still to do (D667).
- **The quests' tab** (D647): the monsters' achievements, the quests and the quests' achievements, by zone and by level, the finished
  ones marked, the ticked ones played at once or made a profile of. It shows the quest played, its step, those that follow and those
  stuck, and lists the notices by board (D666).
- **What a monster answers** (D692): the AI foresees the damage sent back, the spells and the boosts a blow sets off, and strikes from
  the side where the monster does not answer. The damage sent back is measured on 115 blows of the owner's captures.
- **The pages redrawn** (D684 to D691): the prices of every item with their craft, filters and dungeons, what the ticked quests ask for,
  the statistics' overview, the profiles' page, the smithmagic in three steps, the items worth crushing, the resources on the map.
- **The smithmagic tab** (D670 to D672): it weighs the lines of the equipments carried and says which runes to put, for good lines or to
  learn the job, with their price. D3B puts none itself until a capture of the workshop shows how.
- **The zaaps' discovery** (D499): an activity with no setting, "Discover the zaaps", that walks to every activated zaap
  within reach the character does not know, the nearest first, and ends once none is left, each given up named on its card.
- **Published**: the installer and updates through Velopack (D171); the client build's pack, schema and mapping as the release
  `client-3.7.13.17` (D365), then `client-3.7.14.18` (D428), then `client-3.8.2.5` (D609), `client-3.8.4.8` (D615) and
  `client-3.8.4.9` (D631), which the app built from `main` embeds.

## Not measured in game

- Sets of results (D829 to D831): checked by tests only; a whole equipment waits to be had that way.
- Ways compared and results shared (D826 to D828): checked by tests only; the same result by two ways waits to be played.
- Results asked for (D824, D825): checked by tests only; « Garder 500 d'une ressource en banque » waits to be played. The level's time waits for the character's experience to be read.
- Comfort (D819 to D823): every page checked by tests at three sizes of text and of window; the layout of the mock-up waits for the owner, the Spanish for a reader.
- Runes put (D814 to D818): checked by tests on the shape a craft's answer has; no capture holds a rune put yet, and the pool stays hidden until one does (M-13). Crushing by the bot waits for M-14.
- Goals (D810 to D813): checked by tests and measured on the client's pack, not seen in the running app yet; the times stay estimates until the bot has played five steps of a kind; rewards, offering, treasure hunts and souls wait for M-08 to M-11.
- The map (D806 to D809): checked by tests and measured on the client's pack, not seen in the running app yet; a loop's real gain and the undergrounds wait for M-07.
- Defeats (D803, D804): checked by tests on replayed messages, no real defeat read yet; the companion's settings wait for a measured fight with one (M-12).
- Teams (D799 to D802): checked by tests, not yet played by several characters in the game.
- Plannings (D792 to D798): checked by tests, not yet played in the game. The shutdown of the computer and Windows' notifications were never triggered for real.
- Professions and crafts (D786 to D791): the rule of a harvest is measured, that of a craft only on two items. The memory of the crafts begins with test 39. Several recipes in one opening and the crush itself wait for a recording.
- Where to play (D778 to D785): checked on made-up sessions. The time by phase and the settings begin with test 38, so the corrections and the trust need some hours of play to say anything.
- The dungeons as measured (D774 to D777): played on the fake server. A boss captured with a stone and its soul sold were never seen in game: the item the filled stone is sold as, and the delay, are to confirm.
- Fewer dead ends (D764 to D773): the ways are computed on the owner's journals and played on the fake server; the client's way out of a dungeon was never sent in game by D3B.
- The home page and the notifications (D759 to D763): drawn and tested on made-up events, not seen beside a live character.
- The sales (D754 to D758): the history's message is known from captures, its unsold entries only from the public protocol. The advice and the questions are tested on made-up data, not seen live.
- The guards (D750 to D753): tested on made-up data, not seen live. A purchase then a craft of a cheap item is still to be watched (M-04).
- The wealth (D746 to D749): replayed on the captures, not seen live. Opening once the bank, the haven bag's chest and each auction house fills it.
- The ledger (D741 to D745): replayed on the captures, not seen live. A sale made and one travel paid would show it.
- The statistics (D736 to D740): a short session of two characters, and one over midnight.
- The backups (D732), on the owner's database: the first of the day, and one restoration tried for good.
- A purchase budget over a repeated step (D731).
- The quests' corrections (D725 to D729): a mural or a book read by the bot, a journey through a way a quest opened, the Wabbits' caves crossed after the falls, an objective found at its coordinates.
- The breeding (D721 to D724, D730): the stable and a paddock were captured (D832), what is done in a paddock never. To do by hand with D3B open: open the stable and a paddock, put mounts in, add fuel, activate two gauges, take one off, mate, clone,
  take a mount back as an item. The page's figures are to be compared with the game's: the sex, the state, which gauge is which, the length of a beat, the chance shown. A catch with a net, its end without one.
- A crush (D718): its message was never captured. To do: one item crushed by hand with D3B open, the coefficient the game shows compared with the page's, and the
  runes; if the page keeps nothing, the log has the numbers. A price file exported and imported between two players (D720).
- The Dofus' tab (D715 to D717): drawn on the client's data, its run played on the fake game only. To look at: the steps done against the game's own journal, a
  whole Dofus done from the button, the time it took against the one said. To capture: an achievement's reward claimed.
- The archmonsters and the Dofus Ocre (D709 to D714): on the fake game only. To capture: a soul caught with a stone worn (the item and effect it gives), an
  archmonster-seeking fairy used, a soul given to the quest's NPC. To look at: the last blow held until the capture is cast, a guardian's soul taken in its
  dungeon, and a dungeon run for an achievement.
- The loops (D707): the timings measured on the owner's captures, the loop itself never played. To look at in game: its order followed, and what an
  hour brings beside the reckoning. The insides of the hunt and the zones of floors (D706): on the fake game only.
- The purchase, the craft and the quests that use them (D701 to D705): the messages measured on the owner's captures, the activities tested on the fake
  game only. To capture by hand: a craft with its ingredients in the bank, two recipes in one opening of a workshop, a full soul stone
  brought to an NPC. To look at in game: a step shown and done again, the quests counted partial and how many end.
- The bank and the haven bag sold from the house (D698): the messages measured, the activity tested on the fake game only. The companion's placement
  (D699): no capture holds a companion. To look at in game: a sale of the bank with no way to it, and a fight with a companion, recorded.
- The odds of a drop over 200 of prospecting (D700): the line of two prospectings, 106 and 165.
- The seven houses and the price reading (D693, D694): the messages measured on the owner's captures, the activities tested on the fake game
  only. To look at in game: the houses of the souls and of the cosmetics found at all, a whole house read without a refusal.
- What a monster answers (D692): tested on the engine's fights and replayed on the owner's captures, no boss seen fought with it. A
  crush's runes (D690): a players' formula, no capture of one. The pages of D684 to D691: drawn on the client's data, not seen in the running app.
- The effects classes build their turns on (D632): halos and the line from the caster measured on two captures of a Bellaphone;
  mirrored teleports, thefts, dolls, shares of life and heals received tested on the engine's fights only, no capture holding a
  Xélor, a Sadida, a Sram or a Huppermage. The challenges in dungeons (D632) not seen in game.
- The medium and hard challenges, several at once and the bosses' achievements (D633), the enemies' summons left (D634) and the
  shield's worth (D636): tested on the engine's fights, the challenges' and the shield's plans also on turns of the owner's captures,
  none seen in game. Blitzkrieg is left on every turn replayed. The challenges a profile lists (D638), held at any price (D640): tested apart, not seen in game. The challenges
  held to the fight's end and in risky fights (D639): measured on the owner's turns planned again, not seen in game. The order the
  enemies one cast kills die in (D641): measured on six captures, its plans not seen in game.
- Client 3.8.4.9 (D628 to D631): no capture of it, the app not run on it. To see in game: a follower told by the server's event
  that it follows its leader (D630, read in the code only). Not settled without a capture: `ExchangeRequestedEvent`'s two
  characters, `FightMoment`'s turn and round, `FightSpellCooldown`'s two numbers, a fight's attacker and defender. 44 spell
  levels carry a target mask D3B answers as unknown (`imp`, `IMP`).
- The archmonster first on its map (D622): tested on the fake game only. To see in game: the owner's archmonster profiles, on a
  map holding an archmonster's group and a nearer plain one, the archmonster's attacked first.
- Client 3.8.2.5's protocol (D607, D609, D611, D613): pinned and renumbered from the schema and the client's code; the
  owner's idle captures read with 0 conflicts and 0 frames unread. Of the nine guessed pairs, seven are measured on
  players' reports (D611 the end of a use, D613 the fight's, four of them wrong and corrected), and so is the AP and MP
  sum, which holds. Still guessed: `DetailedCharacteristic`'s parts and `PlayerSearch`'s other case; three requests never
  seen in a frame, the guild chest's move (`kew`), following the leader (`iml`) and a party's kick.
- The 3.8 gameplay (D608): read in the client's code and data only, client 3.8.2.5 never fought nor captured. To see in game:
  a monster's relative zone (Broyage, Fouettage, Dard d'Ivoire) striking the cells foreseen, cast along an axis, a
  diagonal and off both; a Bellaphone played by the AI, its lineage's spell at the grade the server lists and its Bellaura
  in the server's spell list or not; a Source dungeon's keeper, which the bot cannot answer yet; a teleport's cost, which
  D3B still reckons at 10 kamas a coordinate.
- The harvest's attacks on its way (D604): tested on the fake game only. To see in game: « Balanced jobs » with its `harvest`
  nodes given `"AttackMonsters"` (the fight profile's 105 archmonsters) and `"CaptureSouls": true`, a soul stone carried: the
  harvest attacking an archmonster's group on a map of its place or of its way and nowhere else, the AI's cut, the stone worn and
  the soul captured, then the harvest going on from that map with the same tour; the AI's odds against a group of the 40s.
- The harvest's lower tiers on the way (D617): tested on the fake game only. To see in game: « Balanced jobs » with its `harvest`
  nodes given `"LowerTiersOnTheWay": true` beside `"CurrentTierOnly": true` and the lower tiers out of `Excluded`: a lower tier
  harvested on a map of the place or of the way, after the current tier's, and no journey going to a map for one alone.
- The fight's placement by the distance to the enemies (D620): tested on the fake game only. To see in game: the app's settings,
  Bots, Fights, Starting cell set to Nearest, then Furthest: the character placed on the free cell nearest the monsters, then
  furthest from them, and in a group each character on its own cell.
- The spells the AI never casts (D621): tested on the fake game only. To see in game: a Sacrier with Berserk listed in Settings,
  Bots, Fights, « Spells never cast », fighting monsters without casting it, from the turn after the list changed.
- The harvest's current tier alone (D599): tested on the fake game only. To see in game: the owner's « Balanced jobs » with its
  `Excluded` lists replaced by `"CurrentTierOnly": true`, each profession's lower tiers left on the maps and on the way, and the
  automatic place following each profession's tier as it rises.
- The equipment kept out of the bank (D592): tested on the fake game only. To see in game: a hunt with the default loot whose
  monsters drop gear, the bank asked for the rest alone, the gear left in the bags; a long hunt whose bags fill with the gear it
  keeps, the run then ending on its card's « l'équipement que le profil garde remplit les sacs »; a group's follower keeping its gear
  at the master's bank.
- Spanish (D554): the 1,853 texts of the studio and the modules translated by the lead, from the English and the owner's
  French, with a glossary of the game's Spanish names as the lead knows them (merkasako, jalató, PA, PM); no Spanish speaker
  has read them, and the names of the official Spanish client were not checked against its texts. The game's own names come
  from the client's `es.bin` and need no review. Seen in Spanish: the settings' headless drawings only, not the running app.
- Wild mounts and souls captured (D533, D565): the nets, the stones and the spells measured in the client 3.7.14.18, the
  slot and its request on the owner's capture of 2026-11-25, worn by hand out of fights; tested on the fake game. To look
  at in game: a hunt in the Bassin des Muldos with « Capturer des montures » and a universal net carried, then one with
  « Capturer les âmes d'archimonstres » and stones against an archmonster: the net or the stone worn before the attack,
  the taming or the soul capture cast, the fight won, its end with the mount or the soul, the stack lessened. The capture's
  state lasts 2 turns and the spell comes back every 3, so a fight ending on the third turn after a cast may capture
  nothing. In a group, a follower's or a summon's casts do not spare the mount, and only the main wears and casts. The
  dungeons' bosses are studied, not built. The mapping of format 26 (18,438 bytes, written on the owner's machine from the
  branch and its captures, the audit with no failure) is published on the release `client-3.7.14.18`, and so is the mapping of
  format 27 (18,728 bytes, D580) that `main` reads from the bank's takes by list on. The mapping of format 28 (18,744 bytes,
  D594), which `main` reads from the follower's join by its master's fight on, is published there too (D595).

- Dungeons (D520 to D529): measured on the owner's captures of 21 and 24 November, played by hand in a party; tested on the fake
  game only. To look at in game: a character alone in Champs or Château Ensablé from door to exit, a keeper and an exit other
  than the four measured, the keyring's charge used up, a room left on foot, a lost fight inside, the bank before a run; and a
  group (D528, D529): each follower at the keeper after its master, the first room's attack once all are in, the followers moved
  room to room with their master, each leaving by the exit's NPC, a follower without its key, the group's bank keeping the keys;
  and the master's spare key given to a keyless follower at the door (D569), an exchange the other way than the bank's, whose
  move by the master into an exchange its follower asked is not measured.
- The miner's door refused on the bank's journey (D517): measured on the owner's capture of 24 November 20:58 UTC; tested on
  the fake game only. To look at in game: an automatic miner banking from a mine's inside, a door's walk refused, the journey
  tried again and the bank reached, no run failed still full. Left: a harvest journey whose only way failed once still says no
  path, and the guild chest's journey keeps no path as no chest.
- The sale in the auction houses (D642): the protocol measured on the owner's own sales, the activity tested on the fake game only. To
  look at in game: the client's own leaving withheld as the house turns to sell, an object the server refuses to sell.
- The bank sold and the bosses' souls (D651, D652): tested on the fake game only. To look at in game: a sale from the bank over two
  rounds, what is unsold put back, a stone worn before a boss, the capture cast, and the soul received.
- The quests and the achievements (D643 to D650): the protocol measured on the owner's captures but for the Almanax. The bot finished eight quests in
  game on 2026-12-29; the prerequisites, the items fought for and the place of the achievements' hunt (D648 to D650) are tested on the fake game only. To look at in game: a notice's monster brought back, an offering from its start to its end, the halls' altars, an
  achievement's category asked again after a win.
- The transfer between the bank and the guild's chest (D550 to D552): measured on the owner's captures (the player's takes out of
  the bank and the chest), tested on the fake game only. First run in game on 2026-11-25, from the chest to the bank: the rounds as the pods allow, and a run stopped while carrying then a chest closed under the takes, both fixed (D563). Seen in game after the fixes at 15:50 UTC: from the chest to the bank, the bags emptied first (D564), 176,234 objects of 54 items in 68 rounds, done. To look at in game: the way from the bank to the chest, a take
  the pods cut, a tab that refuses a type, a full chest (the server's answer unknown), a rank without the right to take out.
  Seen in game on 2026-11-26 12:57 UTC both ways at once, three mules from the bank to the chest and the main the other way: every
  move answered but a bound object retaken each run (D572), and a minute lost in the bank after each stop from the app (D573),
  both fixed and not yet seen in game; the mules' rounds carry only the pods their own load leaves (D550). The takes out of the bank
  by list (D580), measured on the player's own lists, to see in game: a list the pods cut, one the bank refuses.
- Never idle until the server's kick (D518, D519, D567, D568): tested on the fake game only, from the owner's captures of 23, 24
  and 25 November; before D567 no studio profile restarted, which is how the four kicks of 25 November came.
  To look at in game: a miner whose bank journey fails at a mine's door trying again and banking; a harvest that fails, or
  waits on nothing for 10 minutes, saying on its card that it restarts, and going on; no connection closed for inactivity
  while a harvest or a hunt runs. Left: a wait on purpose over 30 minutes, every zone growing back, still sends nothing; after
  six restarts in an hour the run ends and the character idles, saying why; the map's information is not asked again (D60).
- The harvest's safe journeys (D599): tested on the fake game and the pathfinder's types only, reckoned on foot over the world graph
  of 3.7.14.18 (for a character of level 83, 904 maps above its level crossed by 338 journeys fall to 29, the median journey 6
  changes longer). To see in game: the journals' aggressions, which should come only in the place, and the travel entries' changes.
- The automatic place counting a resource no bot saw on the sub-areas listing it (D586): tested on built packs, reckoned on the
  pack of 3.7.14.18 and the owner's 947 graphics. To see in game: the farmer of 200 in the Champs de glace, its frostiz harvested
  and its graphics in `d3b.db`'s `Graphics`; then a sub-area chosen for a resource its list names and its maps never hold.
- The harvest hurrying to the maps whose shortest time is past rather than wait, and its bound from below within a quarter over
  the shortest (D587): tested on the types only. To see in the journals: the Forgelance miner's silences over 20 s and harvests an
  hour, 53 % and 72 on 28 November, and how many hurried arrivals find nothing.
- The harvest's growing back's bound from below and its maps held back after a visit too early (D583), and the maps' elements kept from
  one run of the host to the next (D584): tested on the fake game and the types only. To see in the journals: fewer arrivals with
  nothing harvested on maps the bot harvested 10 to 30 min before, and on maps it found empty before a restart; in `d3b.db`, the ore
  skills' `AtLeastMilliseconds` and the `Sightings` rows.
- The maps no way leads to, kept out of the harvest's next tours (D571), through its restarts too (D581), and the map an aggression
  was lost on until the character is within 20 levels of its highest monster (D582): tested on the fake game only. To see in game: the farmer
  in sub-areas 809 and 519 harvests the maps it reaches and moves on, with no stand of a journey a second.
- Going on full (D578): the harvest's « Nulle part : continuer plein » beside the two chests, the hunt's and the dungeon's
  « Continuer plein, sans banque », tested on the fake game only. Not measured: what the server does over the pods, a walk
  slower as the owner says or refused, a fight's drops kept, a harvest refused or given; the harvest ends, saying so, once the
  server refused three harvests in a row while the character carries its pods or more, so that it does not go round its zone
  for nothing, which the owner may prefer otherwise once seen.
- Mules in fights (D579): « Mule en combat » in the follow's, the hunt's, the harvest's and the dungeon's profiles, tested on
  the fake game only. To see in game: a mule placed away from the monsters, ready, passing each turn at once; its master
  fighting as alone beside it, the mule's blows left out of its odds. Not made: the others' AI still plays for a challenge that asks something of every ally, which a
  mule passing its turns may lose.
- The fight AI off the thread pool and its budget a limit (D508, D509): measured with a harness of N bots planning at once
  on 4 cores and on the replayed captures, not in game; Kestrel's heartbeat not seen late again yet, and the plans of a
  machine slower than the owner's, which the casts cut at three quarters of the budget weaken most. A cast unanswered
  tried again the next turn (D510) and the weapon kept from a state that prevents fighting (D511), on the fake game and the
  captures.
- The harvest's rotation and resources grown back on the way (D506, D507): measured on the owner's four harvests of 23 November,
  the saving reckoned on the world graph, not played; tested on the fake game only. To look at in game: an automatic miner
  going from one zone of its rotation to the nearest not yet gone to, and its journeys between zones shorter than the
  478 minutes of 14 h measured; a farmer stopping, on its way through maps its tour went through, for the cereals grown
  back there, and not for one refused. Known: the protectors' fights, 66 to 202 a harvester in 14 h, 60 to 107 minutes, are
  the game's; the four runs of 23 November hold no harvests, banks nor fights in `d3b.db`, their professions only, not
  looked into.
- A run's fight figures (D505): counted from the fight's end the bot reads, and a death from the character's fighter dead as
  it ended, as `scripts/fights.cs --live` counts them; not yet seen on the card nor in the Statistics during a hunt in game.
- The client's directory (D502): the launcher's `release.json` read on the owner's machine, whose client is on the default
  path; a client installed on another drive, found through it, and the settings' « Dossier du jeu » with its folder picker,
  are not seen yet.
- The Minor Uchronic Elixir kept up (D501): seen in game by the contributor, on the pull request's first version, which sent
  the use without waiting for its answer; the lead's version, through the object's use of D148, is tested on the fake game
  only. The fields of the alterations' records and the grant are the contributor's measures: the owner's captures hold the
  snapshot, always empty, never a grant. To look at in game: a hunt with the flag on and elixirs carried, one drunk at the
  start when the effect is missing, none while it lasts, one as it ends, and none once the bag holds none. The mapping of
  format 25 is published on the release `client-3.7.14.18`, and the app's 0.9.9 reads it.
- The zaaps' discovery (D499): tested on the fake game only. To look at in game: a character of few zaaps given the activity,
  the server's list coming within 5 s of each zaap's map, a zaap's map with two zones, the fights met on the way, which the
  player plays unless the bot's switch has the AI play every fight, and the zaaps it gives up, which may be within reach.
- The Chaferfu a last resort and the Pandawa's drink (D503): replayed on the owner's 8 captures of 24 November against `main`,
  the bot's planning again after each action reproduced by a throwaway probe (git-ignored, `artifacts/bprobe/`); tested on the
  engine's fights only. To look at in game: a group's Forgelance summoning no Chaferfu while it has a blow or a lance to cast,
  and a Pandawa ending a turn drunk by one Bombance, no longer drunk, sober, drunk.
- The summons' control left as the player set it (D500): replayed on 14 of the owner's captures of 22 November and on
  the 4 of the night after, against `main`; tested on the engine's fights only. To look at in game: no character of a
  group casting "Maîtrise des invocations", and an Osamodas's or a Sram's summons still played as the client controls
  them.
- A Huppermage striking in its element and a Pandawa drinking once (D494, D496): replayed on 10 of the owner's captures of
  22 November with `scripts/fights.cs --turns`, against `main`; tested on the engine's fights only. To look at in game: a
  Huppermage of earth casting its earth spells, Cycle Élémentaire still free and planned 42 times in 70 turns; a Pandawa
  ending a turn drunk by one Bombance.
- The Forgelance's lance left on the map (D498): replayed on 13 of the owner's captures of 22 November, against `main`;
  tested on the engine's fights only. To look at in game: a Forgelance with its lance down recalling it (Épilogue on the
  lance, or a spell that kills it) and striking in fire, no turn ended doing nothing beside its lance. Left to the owner:
  Épilogue thrown with the turn's last AP on a free cell, striking nothing, planned 104 times in 227 turns (70 on `main`),
  the lance shielding the Forgelance from the enemies (their blows took 4,526 life from it in a capture, 5,572 from the
  Forgelance), whether one throw too many. Left: 39 of the 227 turns the probe judged better played than planned,
  the bot finding by planning again after each action a walk in pieces the first search misses; the recall in `Walked`
  and `Struck` (a trap or a glyph killing the lance) untested, only the cast's.
- A mine's floors and a resource grown back (D495): measured on the 126 captures D3B played of 18 to 22 November and on the
  pack of 3.7.14.18; tested on the fake game only. To look at in game: the miner on the mine of 193331717 no longer refused
  its ore from above the cliff, then the tour going to its west neighbour and coming back onto the ledge (the host's log
  "came onto map ... from side 4"), or saying it could not; a resource growing back as the character walks off its map,
  the log "stays on map ...", and the harvest. Not measured: whether the server always places the character on the cell
  straight across a ledge's edge (46,900 of 52,658 scrolls did), and the 21 neighbours of 41 to 99 above an element, left out.
- The far walks winning a tie after the reply (D487): replayed only; the owner is to say whether the characters still pass
  their turns far from the monsters. Left: 33 far turns a walk outside the 3 best before the reply would win, 55 where no
  walk beats standing before the reply.
- A follower left behind (D490): read in the code, the master's gate waiting without end; the captures of 18 to 21
  November hold only D464's two stalls, none after it; tested on the fake game only. To look at in game, only when it
  happens: the master's journal saying "Goes on without …", the group going on, the follower coming back and waited for
  again. Known: a follower left behind walks alone and fights alone what attacks it on its way.
- A dispel keeping the buffs the server keeps (D486): measured on the machine's 216 game connections of 3.7.14.18, the
  server ending one by one the buffs a dispel takes and keeping those not dispellable, a Pandawa's Sobre among them; the
  turns of 20 and 21 November replayed, the Pandawa planning its air spell where it planned earth and fire, no other
  breed's damage, kills or reply moving. Tested on the bot's fight state only. To look at in game: a Pandawa against
  monsters that dispel, still casting its element's spells after the dispel, and the farmer's fights against aggressions.
- The blows on the character's allies (D485): measured with `scripts/fights.cs --turns` on the owner's three group runs of
  2026-11-20 and 21, the plans' blows on the other characters 12,035 to 2,581 for 13,631 the turns played took; tested on
  the engine's fights only. To look at in game: a group with an Enutrof and a Pandawa, their zones no longer cast on a
  monster beside an ally at full life, no push of an Iop, a Zobal, an Eliotrope or a Forgelance into an ally, and
  `scripts/fights.cs --live` counting the life their casts take from the team ("life its casts took from"). Left: the
  Forgelance foreseen striking its lances where the server announced little, a push into an ally of the caster's side
  taking a quarter 360 times in 756, not explained.

- The exchange's stacks in one request (D482): measured on the owner's captures of 2026-11-21 evening, the client moving
  many stacks in one request into an exchange with a player; tested on the fake game only. To look at in game: a mule
  emptied in about a second of moves, then D458's 3.5 s, the exchange concluding; the readiness's step after a transfer of
  many stacks is the lead's reading, not measured; a mule carrying an object bound to the account, whose transfer the
  server may refuse whole, the follower then moving its stacks one by one.
- Fights lost in a row while harvesting (D481): measured on the owner's captures of 2026-11-21, 14 protectors' fights, all
  one scarecrow of level 30 against a Pandawa of level 21, 11 lost, each next one at full life; tested on the fake game
  only. To look at in game: a harvest losing three fights in a row going on, the character waiting for its whole life after
  each (the card's "Regaining life after a lost fight"), no disconnection for inactivity. Known: an activity that fails still
  leaves the connection idle until the server closes it, the owner's choice; nothing reads the energy each loss costs, so a
  long run of losses would make the character a ghost.
- The walk round a map action's cell and the tour going round (D488): measured on another player's two captures, the
  loop 58 rounds through the eight maps of a mine of sub-area 525 (168034304 to 168034312, 168165888, 168166912,
  168167424), the ore 507630 of 168034306 never reached as its walk crossed cell 341; tested on the fake game only. To look
  at in game: a miner harvesting that ore, walking round cell 341, and the tour then leaving the mine for the sub-area's
  other maps. Not measured: whether every map action's cell acts on a walk that only crosses it, and one whose criterion the
  character fails; why the server closed that connection 20 s after a walk it left unanswered, nothing it sent saying so.
- The wait for a busy character bounded (D484): read in the code, never measured, the 216 game captures of 18 to 21 November
  holding no step stuck on a busy state; tested on the fake game only. To look at in game, only when it happens: the host's
  log warning "busy ... for a minute at a step's start", then the activity going on, or failing with "Still ... after two
  minutes". A run begun in a storage or a dialog leaves it before its first step (D573), measured four times on 2026-11-26. The groups' stall of 2026-11-19 (a master waiting 30 minutes for a follower whose map change the server
  refused, D464) is another wait, bounded by D490.
- The cooldowns merged (D480): measured on the 130 game connections of 2026-11-20 and 21, the 167 refusals of the Zobal's
  masks on a cooldown the bot now holds and none of the 12,605 casts the server announced on one; tested by a unit
  test of the fight's state, not on the fake game, nor replayed with `--turns`. To look at in game: a Zobal changing mask,
  never refused the mask it took off in the same round. Left from the audit: 17 refusals of the Pandawa's Karcham unexplained, and 179 of the AI's 238 idle turns
  ended with MP left, the nearest enemy 5 cells away or more and no spell landing, 167 of 224 after D472.

- The fight's pace (D479): 0.3 s before each action, none before the turn's end, tested on the fake game only. To look
  at in game: the turns of a group fight about 1.5 s shorter for three actions, the client still showing each action
  before the next, no request the server refuses for coming too soon.

- The placement by the turn order (D478): measured with `scripts/fights.cs --turns` on the owner's game of 2026-11-20,
  07:46 UTC, 24 placements in a group, the cell changed once, no enemy reaching a placement cell before a first turn. To
  look at in game: a fight whose placement cells are within the enemies' first reach, a character playing after them
  kept out of it and one playing first placed where it strikes.

- The game's own following (D476, D477): measured on the owner's games of 2026-11-20, by hand at 05:53 UTC on one map, then
  through the app at 07:12 UTC: the clients walking and changing maps after their leader, each follower on its master's map
  within a second, the server joining the fight and setting the followers ready; two followers paused by their clients'
  walks then, which D477 fixes, tested on the fake game only. Not measured: a door, a zaap, a member whose own option is
  off, a refused request to follow. To look at in game: four subscribed characters of level 10 or more, the bots
  launched, the followers following the master across several maps, a door and a zaap, joining and ready by the game, and
  one whose following is turned off by hand going back to its master's map and following again. The mapping of format
  24 is published on the release `client-3.7.14.18`.
- The party kept and the fight's lock (D471): measured on the owner's game of 2026-11-20 (00:32 to 00:38 UTC), each follower
  leaving the party a follower led, the master fighting alone and closed, and the server keeping that fight's lock into
  the next, the followers' joins refused; tested on the fake game only. To look at in game: four characters in a party
  formed by hand, the bots launched, no follower leaving it, their options turned off, and no fight locked before they join.
  Not explained: for 1 min 45 s the master's gate held no follower, their activities not in the host's groups; the app's
  log of such a run would say why.
- A follower the server holds (D464): measured on the owner's group runs of 2026-11-19 (06:56 and 18:47 UTC), one follower
  asking for its master's map from its exit every 8.5 s for 30 minutes, each refused, until the server closed the group's
  eight connections for inactivity; tested on the fake game only. To look at in game: a group playing for hours, no
  follower stuck on an exit, no disconnection for inactivity.
- One cell each (D456): **seen in game** by the owner on 2026-11-19, main 9b7561f1, a master and three followers through the
  app: every follower kept up, map after map and through the bank's door ("c'est bon, ils suivent tous").
- The invitation at once and a stack the bank refuses (D457): the invitation **seen in game** on 2026-11-19, main 31a47c6a, the
  master inviting its followers at its first step; the master's deposit refused, then its followers' exchanges taken, seen.
- The exchange's pace and the pods seen first (D458): **seen in game** on 2026-11-19, main a752a945: three mules emptied, every
  exchange concluding at once ("ça marche"). The stacks went one by one (54 s for 86): one request since D482.
- The bank's rounds and the food (D459): the owner's report from that test, two empty exchanges after each mule's, 49 s in all,
  measured on its captures; tested on the fake game only. To look at in game: one exchange a mule, and with "Tout sauf
  l'équipement" the mules' and the master's food banked.
- The companion (D443), a player's report of the Astrub Knight left unplayed: the bot plays the character's companion as a
  summon it controls, with the spells the server lists for it, tested on the fake game only and read from the client's
  schema alone, no capture holding a companion. To look at in game, the owner's fight with the Astrub Knight, captured:
  whether the server gives the client the companion's turn and lists its spells, whether the companion casts and walks as
  the AI sends, and what the companion's string and two int32 hold. The mapping of format 21 is published on the release
  `client-3.7.14.18`.
- The mines (D444): the owner's report that the automatic harvest gathers about as much in every profession but the miner's, much
  less, read in the code and measured on the pack of 3.7.14.18 (42 maps of Amakna's mines are interiors D416 left out until a bot had
  learned their ore), fixed and tested on the fake game, not seen in game; neither the report's numbers nor a database that learned ore
  were on the lead's machine. To look at, on one database: "Auto miner" and "Auto lumberjack" 15 minutes each, the ore harvested, the
  mines entered (Mine Hable from the Carrière d'Astrub), the houses entered, and the automatic profile's harvests by profession.
- The challenges' bonus (D438): the option of the hunt's and the harvest's profiles, Drops by default, sent by the AI during the
  placement once the server answered the client's own choice, tested on the fake game only. To look at in game: a fight alone with
  each value (the bonus shown in the challenges' panel, the log line "chooses the challenges' bonus"). In a group, seen in game on
  2026-11-18: the bonus is each character's own, the followers' clients choosing the experience; each follower now sends its master's
  profile's choice (D446), not yet seen in game.
  The mapping of format 19 was never published: format 20 (D442), which holds it, is, on the release `client-3.7.14.18`.
- The challenges read (D461): measured on the captures of 2,980 fights and tested on the fake game; the log lines "the fight's
  challenge" and "challenge ... won" not yet seen in game. Not measured: a fight with more than one challenge, a group's
  challenges, the state's two other values. The mapping of format 22 is published on the release
  `client-3.7.14.18` (the owner's go, 2026-11-19).
- The easy challenges (D466): tested on the engine's fights and the fake game, and the search keeping each measured on the
  captured turns (`scripts/fights.cs --turns`), not seen in game. To look at: a hunt with the profile's default, the log lines
  "leaves challenge" and "challenge ... won" against the challenges' panel, a Statue or a Zombie left by a melee class, a
  Prudent kept. Not measured: Nomade's partial escape, the MP a spell gives in the turn, whether the server counts the summons
  among the allies of Collant and its kin. The pack of format 13 is published on the release `client-3.7.14.18`
  (the owner's go, 2026-11-20), extracted from main's a6150290, 111,906,814 bytes.
- More challenges (D497): tested on the engine's fights and the fight's state, its re-reading before each plan of a turn on
  its own and not through the fake game, replayed on the 83 captures of 18 and 19 November, not seen in game. To look at: a fight of each, the log lines "leaves challenge" and "challenge ... won" against the challenges' panel,
  an Élémentaire kept across turns, a Tueur à vue's next target. Not measured: whether the server counts a summon's, a poison's
  or a trap's blow for the fighter that set it, a heal at full life under Sans-cœur, an enemy's summon as a target or among
  Cruel's and Ordonné's levels, how the server names Tueur à gages' next target. Left of the 43: Économe, Imprévisible,
  Blitzkrieg, Barbare, Mains propres, Intouchable, Survivant, Duel, Chacun son monstre, Partage, Les petits d'abord,
  Deux pour le prix d'un, Doume, Miroir, J'en ai fait un pin's, Conquérant, and the dungeons' Duo, Trio, Quatuor and Chrono, none
  asked; and choosing among the proposals.
- **Step 10 is measured in game only at the very end** (the owner's choice of 2026-11-18): 10b, the challenges' bonus in a
  group and 10c are looked at together once 10c is made, each tested on the fake game only until then.
- 10c1, the group's fights (D440): seen in game by the owner on 2026-11-18, each follower paused from the second fight by its client's own "not ready", fixed by D445 and not yet seen again; otherwise tested on the fake game only. To look at with the owner's two characters: the master
  attacking, its follower joining by request as the fight shows on its map, the master refusing spectators but no longer
  closing the fight, the follower setting no option, the master ready only once its follower is placed (the log line "waits
  for its followers ... to be placed"), a lost fight and the chain gathering again. Not measured: whether the server takes a
  follower's join once spectators are refused, and how long a placement with followers lasts.
- 10c2, the life before an attack (D441): tested on the fake game only. To look at: a follower under the master's share
  ("Heal under") eating the food it carries that only heals, or regenerating, the master's card saying "who regains its
  life" before an action (a harvest, a door, the bank, a zaap, the haven bag, and before the walk to a group it attacks,
  D447) until the follower's life is over the share; its walks and map changes no longer wait.
- 10c3, the group's bank (D442): tested on the fake game only. To look at: a follower full taking the group to the bank,
  its exchange with the master (asked, accepted, each stack moved, both ready), the step the server takes (3 after 3 moves
  in 10a's capture, the lead's reading), a master whose pods fill depositing between two exchanges, the master's deposit of
  what it was given and of its loot (a gift merged into its own stack moved in for its quantity alone, unmeasured in the
  bank), the follower keeping its food, the exchange's windows on both screens. The mapping of format 20 is published on the
  release `client-3.7.14.18` (the owner's go, D442).
- The Pandawa's carrying (D474, 9f6): the pack's Karcham and throws, the night's capture of 2026-11-20 holding one carry (its
  states measured, the carrier then idle two turns) and no throw, the references' model for the rest. Replayed on the 92 game
  connections, the Pandawa's 115 turns plan 2,566 damage instead of 2,534, 51 kills instead of 48, the reply taking 644
  instead of 704, Karcham planned 27 times instead of 7; no other breed moves. Tested on the imagined fight only. To capture
  and see in game: a Pandawa carrying then throwing an ally and an enemy, by Karcham and by a throw spell, the cell it lands
  on, the throw's heal or blow on the thrown, and the carried ally's own turn. Left: the carried's turn, a carrier pushed,
  Porteur's power boosts. Since D483 the AI no longer imagines carrying a fighter whose state holds the state effect 3 or
  4, as Bubble reads them (Lourd, Indéplaçable, Emprisonné), nor one Enraciné or under Pesanteur, the owner's word; no
  capture holds such a carry, the 17 refusals of Karcham of 20 and 21 November (D480) on targets
  in none of those states.
- The Eliotrope's portals (D468, D492): measured on the 217 captures of 18 to 21 November, 1,329 casts through portals,
  937 the Eliotrope's and the others its allies': the cell as the server named it 1,329 times now that a tie between two
  portals is broken by the angle (1,313 before), the share 2% a cell fitting the damage best (Bubble's 2 more fits less). A
  walk or a push that ends on an open portal is teleported onto the chain's last, 777 times in 818, which the AI did not
  know: now imagined, in the search, the reply and the fight's state, the two portals closed until a turn begins.
  On the 8,771 turns replayed, the Eliotrope's plans foresee 2.4% more damage over two turns and 488 kills instead of 477,
  9 fewer plans doing nothing; the Pandawa, the Zobal and the Forgelance within 1%, the others within 0.2%. Not measured in game: the AI walking onto a portal on purpose. Left: the closing effect 1183, the 2% more
  damage each of the Eliotrope's casts through portals gives it for 3 turns (spell 14631), the action 1181's payload, the
  enemies' casts through portals, none captured. The mapping of format 23 is published on the release `client-3.7.14.18`
  (the owner's go of 2026-11-20), and the app's 0.9.4 reads it.
- The Forgelance's lances (D462): its summons searched from the first search, as an Osamodas' are, the owner's choice after the
  study of the AI breed by breed. Replayed on the captures of 18 and 19 November, its 221 turns plan a third more damage
  (5,885 instead of 4,439), 171 kills instead of 120, and the reply takes less (1,546 instead of 1,907); no other breed moves.
  Tested on the imagined fight only; to see in game: a Forgelance throwing its lance. The other breeds' spells that strike and
  summon (the Féca's, one of the Eniripsa's and of the Pandawa's) stay a last resort. A thrown lance is out of its hand until
  its next turn (D465, the server's own rule, measured on the captures; its return as the next turn begins undone by D498): the replay now plans 5,676 damage instead of 5,885,
  162 kills instead of 171, no second throw the server refuses; to see in game: one throw a turn, then what it may cast.
  Trident de la Mer's fork reaches two rows (D473), measured on the captures: its 21 blows on the second row are foreseen
  and sought, Trident planned 61 times instead of 27, the Forgelance's damage planned 6,493 instead of 6,213; to see in
  game, a Trident striking two cells past the cell cast on. Left, each for a session: a pull towards a cell imagined
  stopping beside it where the server takes the target onto it and past it (728 pulls, every breed's), and casts planned
  that strike nothing (7 of the 61 Tridents). The spells cast on the lance (D489, the owner's report of 2026-11-21): the
  lance gives 13 of the Forgelance's spells a range of 1 to 63 and asks them a taken cell, and casts their own spell around
  it; replayed on the 25 captures of 20 and 21 November, the casts planned on the lance 24 to 112, Épilogue on a free cell
  26 to 0, the Forgelance's empty plans 66 to 52 and kills 179 to 184, the Pandawa alone of the other breeds moving, by 4
  casts; to see in game: Effondrement cast on the lance from afar, striking around it. Found and left to the owner: in
  those captures the lance stayed on the map into its thrower's next turn 66 times of 81, against D465's return; made so
  in D498, the lance staying until it dies or a cast kills it.
- The AI in a group (D454, D460): a little bolder beside allies, the enemies' threat weighed 0.75, next turn's damage as alone
  (0.9). D454's approach of 1.1 left 15 turns of 87 empty in the owner's group run of 2026-11-19, main a752a945, a monster in
  reach each time; replayed on its captures, these weights plan a blow on all 15 and twice the damage. Tested on the fake
  fights only; to see in game: the characters hitting when they can, and fewer blows of another element. 10d sets the threat.
- The group's reply (D467): the imagined enemies choosing among a group's characters without the fighter playing's life
  counted twice; replayed on the 83 captures of 18 and 19 November, the blows foreseen on the character in a group 5,237 for
  2,360 dealt (x2.2, x4.5 before), on its allies 28,739 for 13,395 (x2.1), the solo fights unchanged. Tested on the fake fights
  only; to see in game: the characters of a group a little less on the defensive. Left for 10d: the allies' spells and their
  turns in the reply, which keep the whole team's foreseen at twice what it takes.
- The group's bank (D442, D452): seen in game on 2026-11-19, the master full taking its followers' objects, two exchanges never
  concluded, the master still full after banking; now it deposits all it does not wear first and again when an exchange does not
  conclude, tested on the fake game only; a follower no longer copies its master's walk to a door (D453). Left: the invitation and exchange windows the bot answered, left open and closed by hand (D455: closing one is harmless, measured).
- The master's exit taken straight (D451): seen in game on 2026-11-19, a follower beside the exit, one step more unconfirmed, then a
  detour by two maps; now it walks to an exit of its own and leaves from it, tested on the fake game only.
- The followers' readiness (D450): measured slow on 2026-11-19 (6 s when a follower moved, 3.8 s of it waiting for a swap's answer the
  state does not read); the AI now waits 1 s at most for its placement's answer, tested on the fake game only.
- Joining from where they stand (D449): seen in game on 2026-11-19, the followers walking beside their master to the monsters, and
  three to one cell, two held; now they join from where they stand and walk apart, tested on the fake game only.
- The followers into their master's fight (D448): on the owner's retest, the master never waited (the fight's map is not the one it
  began from) and the followers, walking to their master's very cell, were held by the server; fixed, tested on the fake game only.
  To look at: every follower joining, the master's "waits for its followers ... to be placed", the followers beside the master.
- Following in real time (D447): seen too slow in game on 2026-11-18 (the master waiting 29 to 38 s on each map for three
  followers in a chain); the followers now copy each walk of their master as it comes and the master no longer waits after a
  map change, tested on the fake game only. To look at: the followers walking with their master, taking its exit just
  behind it, one that misses a walk catching up by its own paths, and the master waiting only before an attack, a harvest,
  a door, the bank, a zaap or the haven bag.
- 10b, the group (D437): tested on the fake game with two and three bots, partly seen in game (below). To look at with the owner's
  two characters, each in its own client through the app: the invitation by name and its acceptance, a stranger's
  refused, the two options turned off (which of the two is which still unmeasured, and whether the client's window turns
  them on again at the next party), the master waiting on each map until its follower arrives and the card's "Waits for",
  the follower taking the same exit, a zaap and the haven bag followed, a follower's client closed and opened again.
  Seen in game (D437): the invitation, its acceptance and the options turned off, the master acting once its follower
  is in its party, the chain and a client closed and opened again; the client's window for the invitation stays open,
  D3B's acceptance not closing it (closed by hand). A follower that went round, its client not following its first walk
  after the master left, now leaves once the master is placed and tries the same way again: to see again in game.
  Following the leader, the game's third option, is still neither measured nor mapped (D435, D437): a follower of level 10
  and subscribed that has it on is not turned off; a capture of one turning it off is owed before 10d.

- The profile's zaaps (D436): a profile with "Take zaaps" off walking to its place, back and to the bank, tested on the fake
  game only, not yet seen in game.
- Client 3.7.14.18 (D428): its mapping made from pins alone, equal pair by pair to 3.7.13.17's from captures, not yet read on a
  capture of this build; the client following D3B's actions (D60) not measured again on it.
- The harvest on the way (D439): a player's report ("it harvests nothing until it gets to the zone"), read in the code, tested on
  the fake game, not seen in game: a journey back from the bank or between two sub-areas of the rotation stopping on the maps it
  crosses where the profile's resources stand, and going on once they are taken or refused.
- The harvest and the zones of a map (D424): a player's report ("it tries but cannot, unless it stands in front of the resource or comes back from
  another side"), read in the code and measured on the pack (864 maps with more than one zone, 3,673 element and zone pairs on 607 maps), fixed and
  tested on the fake game, not seen in game: that the server refuses a use from a cell two steps away, and that the tour no longer fails on those
  maps. To look at in the client: maps 0, 3333, 3845, 133890, 134403 or 134404, a character in one zone and a resource beside the other's cells.
  D425 (the tour going to the other zone through the world graph, out and back by another map, once per tour) is tested on fake graphs and a fake
  game with a map of two zones, not seen in game. To look at, on the same maps: that the character leaves the map and comes back into the zone of the
  resource (the landing cell's zone is the graph's `toZone`, measured only on the pack), that the vertex of the other zone is the one the character
  stands in once there, the number of map changes the way takes (the cap of six is the lead's reckoning), and the debug lines "the tour will go to
  zone" and "leaves zone ... alone" in the log. A map whose other zone no way leads into is left alone, so is one the graph does not hold.

- The sending (BR4, D410) was run for real from a throwaway tool with the production sink: posts of 0.1 to 20 MiB of random bytes were taken by the owner's
  webhook and 21.5 MiB and more refused (the limit is Discord's, depends on the server's level and may change: a refusal is a result, and the app says to hand
  the file over); a cleaned report of a real capture came back from Discord byte for byte and read by `ReportReader`, with no mention made of an `@everyone` in its
  message; every post was deleted. Not done: a send from the app's dialog, the asset read from GitHub by the app (it is published), a rate limit (the webhook's own limits were
  not reached), a webhook revoked.
- The journal kept on disk (D504) is tested on the fake game, on files the tests write and in a headless window: not yet seen
  over a night in the app, nor its size a day, which D504 estimates at 3.6 MB a bot; the report's 24 hours of journal and the
  host's part not yet sent to Discord.
- The report's dialog (BR3, D410, D411) is tested on view models, with captures the tests make, and in a headless window drawn in both languages
  (form, preview, written), and, since the fix after release v0.9.0, through the real `MainWindow` (Help, Report a bug, form, Preview). v0.9.0's Help item opened
  nothing: the window's switch over its dialogs had no case for the report. Now one table (`DialogKind`) registers and shows each dialog, and a test
  fails when a dialog view model (`IDialogViewModel`) has no row. The dialog sends with one button from the preview, and offers the code and the folder only when the send fails; it shows each character's portrait. The fix reaches players with the next release. Not opened by the owner from the Help menu, not tried on the capture of a real session through a running host
  (which bot, which connection, which capture, the profile and the assets it reaches), and its look is not judged against a mockup.
- The cleaner (BR2, D423) was run on 48 of the owner's real captures of 3.7.13.17: 45 were cleaned with no ticket, secret or name left in any
  output and 3 were refused for want of a character list the translation reads (the tool fails closed); on one of the largest, whose fights `scripts/fights.cs` replays with the same result as the original. What it leaves is said in D421
  (other players' names, numbers, timestamps, the GUIDs of unknown meaning, a name under 6 bytes in a frame too deep or cut short to walk); a
  next build's own opaque strings are found by shape only if they keep it, and the copy is searched for every secret it found before it is returned.
  The report is not yet made by the app, so no report was sent anywhere. `scripts/report.cs --replay` ran on a report of a real capture.
- Recording by default and its retention (BR1, D409) are tested on temporary files, the relay of the tests and view models, and the settings
  and the home page's notice in headless windows, not seen by the owner in the app and not run on a client. The first start of the host after
  the change deletes the game's captures older than 7 days or beyond 1 GB: the owner's 153 captures, which `scripts/fights.cs` replays, would
  go, so he sets `Network:Captures:Retention:Days` to 0 (or copies `captures\game`) before it. The 7 days and the 1 GB are D409's, the lead's reckoning.
- Repeats and sequences as steps (D421, 7r6) are tried on the fake game, view models and headless windows, not on a client and not by the owner
  in the app: a route followed three times (the journal saying its steps in the first pass only), a loop followed until pods at least 90 % (a lap
  long enough overshoots, the condition being read between passes), a list played inside a list with a fight in the middle of its second step, a
  block that holds a route, the flyout of the repeat token and of the condition (the headless window opens no popup), and how the tokens read under
  each step. The list is in D421; it joins the measure owed below.
- Following a run (D419, 7r4) is tried on the fake game, view models and headless windows, not on a client: whether the position told is the
  position lived with real travel (zaaps, `Busy` waits, a map with no path), a fight or a bank cutting the route and the run resuming on the
  same step, a long action while the playhead stays on its step, two accounts on one route, 250 ms against a map every three seconds. The
  list to look at, one by one, is in D419; it joins the measure already owed below.
- The hints on the map (D414) were seen only as headless renders of the real pack and tiles at four zooms, not in the app by the owner: how
  the pictures read, whether the thresholds and priorities (the lead's reckoning) thin them as they wish, the name over the hovered one. The
  pack of format 12 is extracted on the development machine and not published: the app of this change needs it (`scripts/release.cs --publish`,
  the owner's go).
- The zones as a place (D415) are tested on the fake game and in the view models, not in game and not seen by the owner in the app: a harvest or a hunt through a zone's maps, the field that picks it and the words under it, and what the French "Région" (the game's area, once "Zone") reads like to them.
- The profile as an asset editor (D418) is tested on view models and headless windows, not seen by the owner in the app: how the four categories and the "Advanced" folds read (the marks of each rare setting are the lead's application of D415's list), the map beside the form (its tiles were not drawn in tests: the source was empty), a click on the map against a drag, and the narrow band. A sub-area clicked outside the region chosen only raises the field's "not within" problem.
- The Sequencer (D413) is tested on view models and in the headless window, not yet seen by the owner in the app: how a drag feels
  on a long ruler, how the tracks read at the bottom panel's height, whether it is what they mean by practical; no screen reader was
  run on its grid.

- The routes' actions that talk to the game and the profiles playing a list of steps (7d3c, 7d3d): tried on the test game
  only; a real client with the owner is to do.
- The home page (D406) is tested on view models and a headless window, not yet seen by the owner in the app: its look and whether the six recent assets and the characters are what they expect.
- 7d4's editors (undo, dragging, the zones' tools) are tested on view models and headless windows, not yet by the owner's hand
  in the app: how a drag feels, the focus after a move by the keys, the zones painted at several zooms.
- The owner's reports from game answered since 2026-11-06 (D387 to D392): the hunt attacking every group, the tour leaving
  interiors out, the AI fleeing less, the rotation through ten sub-areas and the professions in turn. The numbers 5, 10, a
  quarter and 50 of D391 and D392 are the lead's reckoning.
- Banking by the general settings (D405): the share of pods and the zaap rule are tested on the fake game and in the app's
  view models. A bank journey that outlives a refused zaap is the lead's reading of a player's report (Incarnam to Astrub, 1,500
  kamas the character lacked), not seen in game; the text the server answers to a zaap that cannot be paid, and the cost of a
  zaap leaving Incarnam's world map, are not measured.
- The harvest leaving the houses of a town alone (D416) and weighing the character's level (D417): a player's report ("I still go into
  all the houses in Astrub"), read in the code and measured on the pack and the owner's learned graphics, tested on the fake game, not
  seen in game. A mine whose graphics no bot has learned is no longer discovered by a tour; an outdoor map is never left out for the
  level, only gone to later.
- The players' reports answered by D407: the new curve of the character's life (above 60% a point is worth a quarter) and the
  plan with the fewest actions among equals, replayed on the captures but not played in game; what the server sends of an
  invisible fighter (no capture holds one: the AI keeps its last cell and `Combatant.IsVisible` is never unset); the damage of a
  long push against a wall (the captures hold pushes of 1 to 4 cells, the pack's *Panache DoPou* pushes 10); the players'
  *Chafer* and *Arakne* summons, which no breed of the pack casts.
- The owner's run of 2026-11-20 (D470, D472), measured on its captures and tested on the fake fights only; to see in game: the
  Pandawa with no MP left no longer casting Bombance over and over, and the characters walking to monsters out of their
  spells' sight instead of passing their turns. Replayed on the 92 captures, the empty plans fall from 213 to 157, the damage foreseen as it was.
- The Pandawa swapping Sobre and Saoul with Bombance or Picole instead of striking (D420): a player's report, reproduced on the imagined fight of the pack's spells and fixed in the judge (a state held as the search began is no gain), not seen in game: no capture holds a Pandawa casting either, so what the server sends back of the swap (the two states, the AP given back, state 1) is read in the pack. The player is to say whether it strikes now.
- The Huppermage's runes, the Sram's traps and the Féca's Transhumance (D493): modelled from the pack and the references
  and tested on spells built as theirs; the captures' Huppermage set 376 runes, of mark type 4, and never cast Runification,
  their Féca no glyph, and no Sram of the bot's is captured; to see in game: a Huppermage casting an elemental spell then
  Runification on the same enemy, a Féca's Transhumance on its glyph, a Sram pushing an enemy into its trap.
- Step 9's mechanisms: the Roublard against big enemies with `Fights:Alone`, the Féca's glyphs, an Osamodas's summons and the
  fight map's preview, an aggression, stairs and portals, the inactivity popup, what the client shows once its turn's end goes
  unanswered (D367).

- The effects of D491: measured on the 217 captures of 18 to 21 November and replayed by breed, tested on the imagined
  fight only. To see in game: a character no longer surprised by a monster's reduction of 105 nor by a lowered resistance,
  a Zobal's Appui or a Forgelance's Charge Héroïque planned from the cell it lands on. Left, ranked in the audit: the dodge
  of AP and MP, the damage reflected (107), erosion, the Sacrieur's Souffrance, the caster moved through a portal.

## Next

0. **The 3.8 migration** (D606, the owner's plan of 2026-12-08 in `vendor/D3B-migration-3.8.md`, never committed): (a) tools and
   data, done; (b) the protocol, done (D607), the mapping holding with the owner's idle captures; (c) gameplay, done (D608); (d)
   the release, done (D609): `ClientVersion` 3.8.2.5 and the release `client-3.8.2.5`, then 3.8.4.8 (D615) and
   3.8.4.9 (D631), which the app on `main` plays.
   The app's 1.5.0 holds it (D610). Left: the guesses and unseen requests
   ([client.md](client.md#client-3825s-protocol)) corrected when a bot meets them; then step 10 of the plan, each studio
   profile, route and zone opened on the new pack.
0. **The owner's report of 26 November** (D575 to D579): the transfer's fixes made (D575 to D577's puts), to see in game. Sessions of their
   own: the bank's takes by list, made, mapping 27 published (D580); going on full and the mules, made
   (D578, D579); the harvest's memory, made (D583, D584); and, from the studies of the same day (the session's `artifacts/studies/`,
   git-ignored), the travel's (a scroll that always lands elsewhere, a door never reached) and the AI reckoning half the damage
   groups deal.
0. **The studio made simpler** (D513, the owner's ask of 2026-11-24 for the next release, the choices delegated to the lead), four
   stages each a pull request: (1) the navigation and the shell, made (D513); (2) the home page and the character's card, made
   (D514); (3) profiles and routes, made (D515); (4) the settings and the statistics, made (D516). The four are done; to see
   in the app with the owner. The study
   is in the session's `artifacts/studies/ui-redesign.md` (git-ignored), its plan in D513.
0. **The studio's shell after next** (D540, the owner's « Oui, les 4 premières » of 2026-11-25, the choices delegated), four
   stages each a pull request: (1) the command palette, made (D540); (2) a status bar as VS Code's, made (D541); (3) the layout kept after a
   restart, made (D542); (4) empty states that guide, made (D543). The four are done. Each seen in headless drawings; to see in the app with the owner.
0. **Step 10, several accounts and groups, comes first** (D429, the owner's choice of 2026-11-18). 10a is done (D435):
   the party, a fight joined and the exchange between two characters mapped, format 18, and the party in
   `CharacterState`. 10b is made in code and tests (D437): the party by the bot, the "Follow" activity and the chain,
   to see in game. 10c is three pull requests (D440): its fights (10c1), the life before an attack (10c2, D441) and the
   group's bank (10c3, D442) are made in code and tests; next, 10b and 10c measured in game together, the owner's choice, and 10d, begun with the group's reply (D467: the enemies' target; next, the allies' spells and their turns in the reply, then the group's threat). The mapping 20 (D442) is published on the release `client-3.7.14.18`. Which of the follower's two automatic options is which waits on a short capture (D435).
   What follows waits behind it.
0. **Dungeons, step 12's other half** (D520 to D527, the owner's ask of 2026-11-25), four pull requests: (1) the pack's dungeon
   table, format 14, and entering, merged (#429); (2) the rooms' chain, each room's group fought and the server's move followed,
   the rooms left on foot, a lost fight, merged (#432); (3) the exit, the runs, the bank and the form, the activity in the
   catalogue, merged (#435); (4) the group, each follower entering and leaving by itself, the group's bank keeping the keys, made
   in code and tests (D528, D529). The study is in the
   session's `artifacts/studies/dungeons.md` (git-ignored). The pack of format 15, which holds the dungeons and the Spanish texts (D554), is published on `client-3.7.14.18`, for the app's 1.0.0 (D561).
0. **The AI playing the challenges** (D461, the owner's ask of 2026-11-19), three sessions: the challenges read, done in
   code and tests, mapping format 22; the challenges' table in the pack and the AI playing for the easy ones, done in code and
   tests, pack format 13 (D466); eleven more of the owner's list, the kills' order and the targets among them, done in code
   and tests (D497); left, choosing among proposals and the challenges no one asked for.
0. **The harvest going to another zone of its map** (D424 (b), D425) is made in code and tests: to look at in the client with the maps listed above.
0. **The refactoring and tidy-up session** (D399 to D401) is mostly done: `decisions.md` is cut in files by group of the index,
   `client.md` has its game connection apart, `AssetsViewModel`, `BotActor`, `HarvestActivity`, `WorldMapView` and `Imagination`
   are under 900 lines, BenchmarkDotNet is gone. The two files that stayed over 900 lines, `FightJudge` and `RouteEditorViewModel`, are cut too.
0. **Bug reports with the player's capture** (D409 to D411, D422, D423): BR1 and BR2 are made. The game connection is recorded by default
   with its retention and the notice (`Network:Captures:Game`, `CaptureRetention`); what names the account in a capture was measured
   ([client-game.md](client-game.md#the-game-what-names-the-account)) and the cleaner hides it by value (`CaptureScrubber`, D423); a report is
   written and read as a zip with a manifest (`ReportWriter`, `ReportReader`) and `scripts/report.cs` unpacks one. BR3 is made: Help, Report a
   bug writes the file with its code, and BR4 is made: a click sends it to a private Discord webhook (`DiscordReportSink`), read from the asset
   `webhook.txt` of the release `report-channel`, which `scripts/release.cs --report-webhook` publishes, and which is published.
   The journal is kept on disk and its last day joins a report (D504). What is left is to see it in the app.
1. **7r4, following a run, and 7r6, repeats and sequences as steps, are made in code** (D419, D421), to try in game with the owner's lists; then 7e.
   7r6 left: the condition read between two steps of a route, and, or and not in an "until" (7e's), a pass of a repeated one-way route on the card,
   the lists that repeat a route shown on the route. What 7r3 and 7r4 leave: the map's frame, a panel taller for the Sequencer, the steps already
   passed dimmed on the map, and recording in the toolbar, which waits for the measure in game.
2. **A measure in game with the owner**, before anything else of step 7: the list above, and what 7d4b will record.
3. **Session 7d4b**: recording while playing and Simplify (D299, D394), once the events it reads are measured.
4. **7e and 7e2**: the canvas of behaviors, then 7f to 7i (nodes and planning, debugging, the AI's fight preferences, sharing).
   The breeds, set aside since 9f5, come back once these are done (D306).
5. **Then** step 9's remaining mechanisms, and steps 10 to 13 (several accounts, marketplace and crafting, treasure hunts and
   dungeons, the owner's profession scripts).

The measure in game is worth a session of its own before 7e grows the code further.

## Open questions

Q5 (the fight formulas left: shields, AP and MP removed, erosion), Q12 (what quests, breed and the server's codes gate),
Q16 (casts and walks the server refuses that the rules allow), Q17 (numbers rewritten on the wire per build, D607), Q18 (the guild chest's tabs and its refusals). The table is at the end of
[the open questions](decisions/open-questions.md#open-questions).

## Known debt

- Fighting for items (D623 to D627): the bank's counts are as a bot of the host last left the bank, kept per account; the bot
  does not know the server, so an account playing on two counts their banks as one, and what changes the bank through no
  connection D3B plays is not seen until a bot next leaves it, so a run may then end on a goal it believes met. How often
  each monster of a sub-area is met is not in the client's data: the planner counts each alike. The global drops and the
  server types' coefficients are left out of the pack.

- The 3.8 migration's gameplay (D608): the Source's dungeons (208 to 225) need no key, but the door answers no keeper's reply
  of theirs (« Entrer dans le Puits. », « … (mode aventure). », « Reprendre … »), so a profile naming one is refused at its
  door; which reply enters which mode is the texts' alone, to read on a capture of the door. The AI foresees nothing of 12
  effects of the Bellaphone's spells and plays the Bellaura, 0 AP, as any spell the server lists. `TeleportCost` keeps 3.7's
  fees, which may refuse a zaap the server no longer charges. A relative zone's centres are aimed among a level's
  `CellsPerLevel` cells nearest the enemies, which may leave far ones out. Format 17 changed twice and no pack of it is
  published: a local `data-17.pack` made before D608 must be extracted again.
- The harvest's safe journeys (D599): a sub-area's level stands for its monsters', since the client's data does not tell an
  aggressive group from another; a sub-area of the character's level may still hold aggressive groups, and one above it none.
  Which maps hold aggressive groups is to learn in game, from the groups seen, the aggressions met or the map's flag (D236).

- Dungeons (D526, D527, D598): what the activity knows of a run is its own memory, so that a host restarted with the character on
  the map the boss's win leads to leaves by its NPC (D598) but does not count what that run brought; and only the loot of
  the fights the activity saw is banked, a character already full of earlier loot ending the run still full, as the hunt's.
- Dungeons in a group (D528, D529): a follower knows the dungeon it is in only from its master's activity and its own memory, so
  that a follower whose host restarted inside a dungeon its master already left finds no way out and is left behind (D490); a
  follower that did not join a room's fight, not moved on by the server, may find no way to its master's next room. A master's
  dungeon run inside a behavior's node is read by its followers since D567, not seen in game.
- Banking (D568): the client's own two requests to leave, 5 and 40 ms after an exchange ended, close the banker's dialog D3B opens
  1 ms after it, measured on the four captures of 25 November; the ladder's next rung tries again, so a rung is lost each time.
- Harvesting, the automatic place (D571): a sub-area is ranked by all its maps (D166) and drawn once one of them is reached
  (`SubAreaReach`), so the farmer's sub-area 809 ranks for 34 maps when one is reached. The tours now keep the maps no way
  leads to out, but a sub-area whose maps are all left out or shut can still be drawn again, a new tour each round of the
  rotation, one journey with no way each time.

- `D3B.Bot` is about 17,900 lines in 224 files and `D3B.Studio` about 6,300 in 141 (D393). The border is the compiler's, one way:
  `D3B.Studio` references `D3B.Bot`, which knows nothing of it. Left over: `D3B.Studio.Routes` reaches the harvest and the fight
  through `MapHarvest` and `MapFight`, now public, so a module of `D3B.Bot` cannot declare nodes (the node API is the studio's):
  a future module in a project of its own can. Nine members and types of `D3B.Bot` became public so that the studio could use them
  (`BotContext.Actor`, `BotActor.Time`, `Log`, `PauseAfterStep`, `SettingDefinition.TryRead`, `ActivitySettingsBuilder`'s
  constructor and `Build`, `MapHarvest`, `MapFight`): a narrower seam would be a task of its own.
- Files over 900 lines (D399): `Imagination` is again (976 lines after D485 to D491), to cut with the replay of the captured turns. `FightJudge` (890, from 1,365: its pure turn arithmetic is `JudgeTurns`, its damage tables and landing caches `JudgeTables`, its odds `JudgeOdds`; its score's terms, threat, approach, marks and buffs stay in it, cut only with the replay of the captured fights, `scripts/fights.cs --turns`, compared before and after) and `RouteEditorViewModel` (886, from 1,238: its texts, map scene, step rows, action forms, undo history, path planning, typed anchor, trace and world menu are cut). `AssetsViewModel` (885), `Imagination` (864, its pure fighter helpers are `ImaginedFighters`), `WorldMapView` (848, its hit test is `WorldMapHitTesting`), `BotActor` (723) is cut; `HarvestActivity` is again over (1,014 after D518 and D519), its rotation (`Draw`, `PlacesOf`, `RotateAsync`, `NextOf`) the next part to take out. `D3B.Bot` stays one project: its core (`Runtime`, `Activities`, `Banks`, `Movement`, `Journal`, `Characters`) refers to itself both ways, `Harvesting` and `Fighting` are the leaves.
- Undo has two histories: the route editor keeps its own snapshots (D375), the list of steps, the profile and the zone editors use
  `UndoHistory` (D394). Moving the route onto it is a change of no use by itself; do it when the route editor is next opened for another reason.
- The zones are read by the harvest and the hunt as a place (D415) and by their editor; a zone is not yet a filter of the Automatic place, and the nodes and conditions of 7f do not read them.
- `GroupJudge.OddsOf`, `Beats`, `Winnable` and `Share` are called by nothing in `src/` since D387, only by
  `scripts/fights/HuntBench.cs` and their tests. D387 kept them on purpose, for that bench: if the bench is dropped, they go
  with their tests; `Allows` and `Character` are alive.
- `docs/decisions/` is cut in files by group of the index, about 100 KB at most each (D401): read the index, then the file of the area worked on.
- The tests under load (2026-11-20): a test host that hangs, killed or timed out, leaves the summary's `failed` at 0 and lowers
  its `total`, the lost host counted only on its `error` line: read that line before trusting a count. CI now keeps a dump
  of a host that hangs five minutes or crashes (the `test-dumps` artifact). Fixed: a fight's pilot left waiting as its bot
  stopped held `Bots.DisposeAsync` forever; and, on 2026-11-21, a test moving the fake clock once just after it saw a step
  end, before the delay that followed set its timer, which then waited for a clock that never moved again:
  `BehaviorActivityTests.AListThatRepeatsReportsItsFirstStepAgainWhenItStartsOver` and eight more of its class, one of
  `FollowRouteTests`, two of `ActivityRunTests`. Eight of them then awaited the run's end or its next step with no deadline,
  which hangs the host rather than failing a test: the likely cause of `D3B.Studio.Tests`' 14-minute hang. And
  `HarvestViewsTests.AGivenProfileIsReadOnlyAndItsCopyIsTheProjectsOwnWithItsValues`, which hung three runs of six under
  load: its asynchronous block was dispatched as a value, so what it resumed after a save ending late went to an interface
  thread no longer running it. Not explained: `D3B.Studio.Tests` once ending with zero tests and exit code 1; its next
  occurrence leaves a dump. Fixed on 2026-11-22: `HarvestActivityTests.AHarvestWhoseWalkTheServerCutsByMovingTheCharacterLeavesItsMapGoneThrough`
  (D488), once red in a whole run, its map left `Probable`: the walk's refusal ended the use, and the harvest looked at the map
  before the bot's state applied the next map, sent just after it. The test now plays the measured order, the refusal and the
  next map answering the walk's confirmation, which ends the walk on its delay; the harvest also looks again at the next step,
  a test holding the next map until the step is over. And
  `GroupGateTests.AMasterGoesOnWithoutAFollowerMissingFiveMinutesAndWaitsForItAgainOnceItIsBack` (D490), which hung two
  runs of sixteen under load, and its neighbour `AFollowerLeftBehindIsWaitedForAgainOnceItLeftTheMapItWasLeftOn` the same
  way: the master's gate said whom it waited for before it set the delay it waits on, so that the test's jump of the clock
  could fall between the delay's measure and its timer, which then counted five minutes from the jump. The gate now sets
  its wait first; both tests await the master's action with a deadline. A wake of that wait between a test's two moves of
  the clock, which says nothing new, still leaves the same gap, a red test now rather than a hung host. Seen failing under load (ten test hosts at once) and not fixed:
  `GroupGateTests.AFollowerOnTheMapButOutOfThePartyIsWaitedForAndInvitedAgainEveryTenSeconds` (seven runs of twenty-one, its
  clock read some tenths late as the bot lags), two of `GroupFightTests` and
  `FrameRecorderTests.ABotsFramesAreRecordedFromItsConnectionsFirstFrameBothSidesAndD3BsOwn` once each; the group and
  fight tests move the clock once after a settle in about 25 places, not looked at. On 2026-12-31,
  `GroupFightTests` under the whole suite's load failed in four runs of twelve, before test 28's changes as after; none failed alone.
  Looked at on 2027-01-01, three causes found. A quest's activity said it was waiting before it said why: fixed in the code. A host
  disposed does not wait for its services' last writes, so that the test's folder was still in use: its deletion is tried again.
  The interface of the app's tests was made anew for each, and could be taken by the thread of a test beside: one now serves them all.
  The groups' tests wait for 50 quiet milliseconds instead of the first 50. Not reproduced, so not proved fixed: `GroupFightTests` (14 hosts
  at once) and `FrameRecorderTests`.
