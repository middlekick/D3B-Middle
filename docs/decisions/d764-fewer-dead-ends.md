# Fewer dead ends, better resumptions (D764 to D773)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D764: A character left in a dungeon goes out of it before it is said lost

*2027-01-01.*

- Replaying the owner's 221 journeys that found no way: most began in a dungeon's room, left there by a defeat or a run cut short. No way of the world leads out of a room.
- The client has a button for it, `DungeonLeaveRequest`, now readable (mapping format 47): the server moves the character to the dungeon's entrance. From the map the boss's win leads to, the exit's NPC is used.
- Asked once a journey, never towards a room of the same dungeon, never while the running activity plays the dungeon.

## D765: A walk the client did not follow is tried once more

*2027-01-01.*

- Measured: the client followed none of the walks to a map's only exits, then did three seconds later. The journey gave up in between.
- Once every other way is excluded, the exits not walked to are tried again after 3 s, once.

## D766: A way that is missing is named

*2027-01-01.*

- « No way » told nothing to do. The reason now names what shuts the way: the item, the quest, the level or the alignment asked by the passage, or that none is known.
- Computed on the 221 journeys, not seen in game: 85 now arrive, 42 name the missing passage, the others lack what the journal did not keep.

## D767: The NPCs' ways are those the captures show

*2027-01-01.*

- A passage by an NPC is used when the owner's captures show the reply and the map it led to, never from a site.

## D768: The same failure three times is not tried a fourth

*2027-01-01.*

- An activity restarted up to its hourly limit on a cause that does not change. After three failures of the same cause (2 to 7, in the settings), a list goes on without that step, and a single activity ends, saying why.
- The cause is the text's key, not its words: two zones without a way are two different values of one cause.

## D769: The turns the inactive client would end are counted

*2027-01-01.*

- On the 51 captures: 7,758 fights, 6,907 with the client inactive; 12,178 turns, 8,500 ends asked for by the client by itself, none lost, since D367 withholds them.
- The run now counts both, and the session shows them only when there are any.

## D770: An error says what was wanted, what was tried and what to do

*2027-01-01.*

- Each event unfolds in facts: the activity and its reason, the tries, the advice for that family of causes, whether it can be resumed, what it cost.
- The button resumes or starts the activity again, through the same checks as the home page. D3B proposes, it never resumes by itself.

## D771: What D3B's closing cut is said at the next start

*2027-01-01.*

- A session open when D3B stopped is closed at the next start, and noted once for its character. It covers a fight, a journey or a purchase alike: what was spent is in the ledger from the server's answer, and the activity checks the game's state anew when it is resumed by hand.

## D772: A sandbox beside the owner's data

*2027-01-01.*

- `--Sandbox:Path <folder>`: a made-up database, a copy of the profiles taken once, and a folder of its own for the journals, the captures and the preferences. A banner says so as long as it runs.
- The game is the real one: what a character spends there is spent. The banner says it too.

## D773: The steps the owner showed can be read, shown again or forgotten

*2027-01-01.*

- They were learnt for good (D664, D705): a wrong one was replayed for ever. The quests' page lists them with what the bot does there.
- Forgetting is undone as long as the page stays open. Showing again forgets the step, then learns from what the owner does.
