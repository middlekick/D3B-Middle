# The Dofus, what gives them and the way to each (D715 to D717)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D715: The Dofus and what gives each are read from the client

*2026-12-30, the owner's ask: every Dofus that can be obtained, with its picture, its effect and how to get it.*

- **Measured** in the client 3.8.4.9: 35 items of type 23. An achievement's reward gives 23 (`achievementrewards`), a quest step's three (`queststeprewards`):
  Dofawa, Dotruche and Argenté Scintillant. The Ocre comes from quest 439, whose steps name no reward: the extractor names it.
- Four have no source in the tables, and are listed as such: Kaliptus, Cacao, Dom de Pin, Jyfus. What is said of them comes from the guide's page, in
  the app's own words. The four other items are props a quest shows, left out.
- **Pack format 26**: `DofusCatalog` holds the Dofus, the text of the power each gives (the spell effect 1175 names), and the achievements on
  their way, with those quests ask for: 103 achievements, 533 objectives, each a quest, an achievement, an item, or words alone.

## D716: One button does everything, and says first what it costs

*2026-12-30, the owner's ask.*

- The tab lists the 31 Dofus with how far the character is. The one chosen shows its quests in order, what they ask of the character, their dungeons, and the
  resources they take: held in the bags or the bank, missing, at the game's average price.
- "Do everything" opens a summary: the quests tried, those above the character's level, the time, the cost, and the steps left to the player. Nothing
  starts before the second button. **Purchases are off** each time the app starts; ticked, they follow the budget and the most paid of D702.
- **No activity of its own**: the run is the quests' activity with the quests left, or the Ocre's (D710) for the Ocre. Both already gather, craft, buy, run the
  dungeons, and say what they leave and why. A second one would do the same with other faults.
- **It goes on where it stopped** because nothing is remembered: the quests left are read again from what the server says is done.
- **Not done**: claiming an achievement's reward. The message was never captured; the summary says to claim it by hand.

## D717: The way to a Dofus is made of its quests and those they wait for

*2026-12-30.*

- `DofusPath` walks the achievement down to its quests, each behind the quests its start criterion asks for, whatever the character's level. Of several quests
  that meet an objective: the one done, else under way, else the one the bot does best.
- An objective that names no quest, such as "talk to someone", is a step by hand. So are an event's quests, which the pack leaves out (Dokille).
- What the quests left ask besides is said once: the highest level, professions above the first level, an alignment, items to hold, other Dofus among them. The side a
  character chose is not known: it is said without a verdict.
- **The time is a reckoning**, never measured: 90 seconds of journey for a step, two minutes a fight, two minutes a room of a dungeon. Gathering is left out.
  Durations kept from real runs would replace it. The client's own `duration` of a step was looked at and left: its unit is not known.
- **Checked** on the client's data: 27 ways, from one quest (Dolmanax) to 132 steps (Argenté Scintillant).
