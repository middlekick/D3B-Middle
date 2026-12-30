# Every auction house, their real prices, the profile's cards and the activities' colours (D693 to D696)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D693: The sale goes to the seven auction houses

*2026-12-30, the owner's ask: sell the smithmagic runes, the archmonsters' souls and all that was not sold yet.*

- `AuctionHouseKind` names seven houses: resources, consumables, equipment, runes, creatures, souls and cosmetics. An item goes to the
  house its type belongs to (`AuctionHouses.HouseOf`), its category otherwise. The houses chosen by default stay the first two: what a
  profile sold before does not change.
- **An equipment well rolled is kept.** Above `MostQuality`, 95 % of a perfect roll, it stays in the bags, named at the end: the lowest
  price is that of an ordinary roll. An average roll already weighs about 88 to 90 %.
- **Never sold**: a full soul stone (type 85), whose worth is what it holds, and the keys unless asked for.
- **Not measured.** The houses of the souls and of the cosmetics are in no capture: their graphic and interactive come from the game's tables.

## D694: The prices are read in the auction houses, and stand for the average

*2026-12-30, the owner's ask: have the bot go through every item of the auction houses for its real price.*

- **Why.** Over the owner's captures the lowest price is a tenth of the time under 0.36 of the average, and up to twice above it.
- The activity `auction-prices` lists each type of the houses chosen, then opens each item's row, the dearest average first, and leaves out
  what was read less than twelve hours ago. It buys nothing. It keeps the pace of the owner's own browsing, about a hundred items a minute.
- `PriceLearner` learns from any row opened, by the bot or by hand. `PriceBook.Prices` gives the price read for seven days, then the
  game's average again; a price over ten times the average is left out, as one seller can ask anything. The estimates, the balance of a
  session, the crafts and the crushing all follow it. The change since the day before still compares two averages.
- The database keeps the last reading of each item (migration `Market`), the mapping goes to format 38 with four messages.
- **Rejected**: reading only the items carried, which says nothing of what to farm; a price from a website, which is not the server's.

## D695: A profile's settings are cards by topic, folded one by one

*2026-12-30, the owner's ask: the settings in a better order, better drawn. Amends D676.*

- A section says its topic (`SettingTopic`), which gives its icon and its colour (`Looks`). "Care and fights" becomes four: fights, care,
  captures, and what to do if something goes wrong. The settings keep their keys, so the profiles saved are read as before.
- A card's title says how many rare settings it hides and opens them alone; the button at the bottom still opens them all. A section
  with rare settings alone shows its title, where D676 hid it until asked for.
- The help's sign is always seen, in a column of its own, rather than on hover.

## D696: An activity has one icon and one colour everywhere

*2026-12-30, the owner's ask: colours and icons on the profiles' page, to tell them apart at a glance.*

- `Looks.OfActivity` gives both, to the profiles' cards and their groups, the home page's choices and the profile's header. The palette kept
  colour for states alone (D530): an activity's is a second use, on its square, its card's edge and its name only.
