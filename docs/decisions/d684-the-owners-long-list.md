# Prices, quests, statistics, profiles, smithmagic, the map, and the monsters' answers (D684 to D692)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

The owner's list of 2026-12-30, whose first half is D677 to D683.

## D684: The pack holds what the professions craft

*2026-12-30, the owner's ask: equipments beside the drops, what a quest needs beforehand, and what is worth crushing.*

- `RecipeCatalog`, one line an ingredient: the item, the job, the ingredient and its amount. The pack's format goes to 23, so the pack is
  extracted again; `CraftCost` adds the ingredients up at the average prices, and says nothing when one of them has no price.
- **Left out**: the cheaper of buying an ingredient and crafting it too, which would follow the recipes down.

## D685: The prices' tab holds every item sold, and is searched by level, zone and dungeon

*2026-12-30, the owner's ask: only the dropped items showed.*

- Equipments, consumables and resources, by category and level, with where each comes from first: a drop, a craft and its cost, a
  gathering or a purchase. The farming side ranks the dungeons beside the sub-areas, by level and by kind.
- A dungeon is reckoned as measured on 100 fights of the Royal Gobball: a fight a room, the bosses in the last, the key taken off. It
  is ranked only when the character should win every fight.

## D686: The ticked quests say what to have before they start

*2026-12-30, the owner's ask: a table of the items to buy beforehand.*

- `QuestNeeds` adds up what the ticked quests and those they bring along ask for: what the bags hold, what is missing, its price and
  where it drops. A quest item, which nobody sells, is left out, as the quest itself gives it.

## D687: The statistics open on what the period brought

*2026-12-30, the owner's ask: better statistics.*

- Four figures first (kamas, kamas an hour, time, fights), a chart by day, then the profiles by what an hour of each brings; the
  sessions' list comes below. The items count at the average price, as D683 has it.

## D688: The profiles have a page of their own, and the map its tab

*2026-12-30, the owner's asks: the profiles better sorted, the app simpler and its parts in one place.*

- A card a profile: what it plays, what it brought an hour, and a button to start it, by activity or by the owner's folders. The
  side bar's list stays in the advanced mode.
- The menu shows the map for everyone, and opens a page a button: home, characters, profiles, quests, prices, statistics,
  smithmagic, map. The library and the routes wait for the advanced mode.

## D689: The smithmagic is a path of three steps

*2026-12-30, the owner's ask: the tab was not understood.*

- Choose the equipment, choose the aim, put the runes in the order given. Each line says its state in words (good, to raise, over),
  and a fold says how the reckoning works. What it reckons is D670's, unchanged.

## D690: What is worth crushing is ranked by the coefficient from which it pays

*2026-12-30, the owner's ask: try items and find those worth crushing.*

- For an item bought or crafted, `RuneBook.CrushOf` gives the runes at 100 %, with a focus or without, and the coefficient from which
  they pay for it. The list goes by that coefficient, or by the gain at the one typed.
- **Why the coefficient is typed.** The server alone knows it, by item, and it falls as an item is crushed. Reading it needs a
  capture of a crush, which the owner has not recorded yet.
- **Not measured.** The rate of runes a point of weight gives is a players' formula. It scales every item alike, so the order holds if it is
  wrong; the gains in kamas do not.

## D691: The world map shows the gathered resources, job by job

*2026-12-30, the owner's ask: filters by profession, with their icons.*

- A tick a resource, by job and level, each with its picture, drawn where `WorldElements` holds its graphic. One D3B has not come
  across shows a dash: the client's files name the graphics, and only the server says which resource each gives.

## D692: The AI foresees what a monster answers to a blow

*2026-12-30, the owner's ask: understand the monsters and the bosses, their damage sent back and their blows that kill from beside them.*

- **Before.** The AI knew a monster's spells and resistances, and ignored whatever a blow sets off: damage sent back, a spell cast on who
  strikes, a boost or a state gained.
- The server names every buff a monster holds, with the effect of the pack it comes from. `Blows` reads the blows that effect waits for
  (any, from beside, from further, an element, a weapon, a push), and `Imagination` plays the answer once the blow lands: the spell
  by who casts it, the boosts, the states, the death. An answer sets off no other. A share taken of some blows only
  (`Combatant.BlowShares`) is no longer lost.
- A monster that answers from beside it, or from further, is also struck from the other side of that line: the search walks there
  first, where it cast from its place before.
- **Damage sent back, measured** on the 115 blows the owner's captures hold: every one was sent back, at any distance, in its own element and
  whatever its size. It is the monster's characteristic 50, less the striker's fixed critical reduction on a critical hit, then the
  striker's resistances: 73 foreseen to a point, 110 within 5. A buff of 107 is known by two blows, 46 sent back for 20.
- **Replayed** on 903 turns of the owner's captures: three lots of four plan the same, the fourth foresees 281 kills instead of 285 and
  a reply of 17,032 life instead of 16,468, as answers now cost something. The searches take about as long.
- **Rejected**: a list of the dungeons' bosses and their tricks, written by hand: the pack holds them all, and the server says
  which ones are on.
- **Not covered**: what waits for something else than a blow (a turn's start, a cell entered), beyond what the glyphs already do; an
  answer drawn at random.
