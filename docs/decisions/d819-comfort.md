# Comfort: text sizes, tables, search, and profiles shared (D819 to D823)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D819: The whole window grows with the texts, menus and dialogs too

*2027-01-01.*

- Three sizes, 100, 115 and 130%. The window's template is laid in a `LayoutTransformControl`, rather than each of some hundred written sizes changed: nothing is forgotten, and a drawing stays at the scale of its words.
- A popup follows what it opens from (`Popup.InheritsTransform`), set for every one of them in `App.axaml.cs`. Checked on a real window of Windows, outside the screen.
- The least size of the window grows with it, up to the screen's. `ComfortViewTests` opens every page at the three sizes of text, of window, and in the three languages: no word cut, no control without a name.
- Compact rows, full screen (F11) and a dim colour raised to the contrast asked of small texts (4.5 to 1) go with it.
- One `TableLayout` holds the sort, the widths and the columns shown of the quests, the archmonsters, the items and the resources, kept by table. The jobs are a tree, and stay one. No library was added.

## D820: Back goes to the tab before, and the filters are kept

*2027-01-01.*

- The editor remembers the order of the tabs shown: Alt and an arrow, two buttons, or the mouse's side buttons. A tab closed is left out.
- Ticks, choices and bands of levels are kept by page. The text searched is not: found again a day later, it would hide the list without a word.
- The search looks for items, quests, monsters, dungeons and Dofus, accents and capitals apart, and opens the page that holds the one chosen. Commands are never cut: past forty, the characters' were missing.

## D821: A profile keeps its last versions, outside its folder

*2027-01-01.*

- Each save puts what was there before in a folder beside the project's, twenty by asset at most, so that the project's own folder stays what the owner wrote.
- Going back saves the present one as a version too: it can be undone.

## D822: Profiles are given in one file, without a character's name

*2027-01-01.*

- A `.d3b.zip` holds the profiles shown and every asset one of them names, so that none arrives half empty.
- The names of the owner's characters are taken out of the copy, in a single export too. An asset named after one loses it there as well.
- An import takes only the kinds of assets D3B knows, and passes over one the project already has as it is, and gives a new name and id to one that differs rather than write over it.

## D823: A hard setting says an example

*2027-01-01.*

- One sentence with figures, after the words that explain it: spending, bank, selling, buying, zaaps, levels of the quests, life before a room.
- The Spanish was never read by a Spanish speaker. A list of every text, in the three languages, is made for one; its checks found no text left in English and no value missing.
