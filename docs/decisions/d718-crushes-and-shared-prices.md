# What a crush gave is remembered, and prices are shared by file (D718 to D720)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D718: Every item crushed is remembered, and an unknown coefficient is said unknown

*2026-12-31, the owner's ask: the coefficient was typed by hand and forgotten.*

- **The message**: the public protocol of the same build (AerafalDev/Dofus-Protocol, MIT) names `DecraftResultEvent`, whose shape only one obfuscated type
  has, `csmd`: pinned as `CrushResultEvent`, mapping format 42. **No capture holds a crush** (42 captures looked at): what follows is not seen in game.
- An item says its stack, two coefficients and its runes; each rune is three numbers with no names. They are told apart by what they are: the id is the one that is a
  rune's in every row, the count the one that matches the runes come into the bags, else the only one filled. Else nothing is kept, and the log says the numbers.
- **1 or 100 for 100 %** is told by weighing the runes against what the item's own lines would give at 100 %: the two readings are a hundred times apart, so the
  players' formula may be off by several times without a doubt. When neither fits, the coefficient is kept as unknown.
- `CrushLearner` notes each crush of any session, by hand or not: server, item, level, lines, coefficient, runes, both worths that day, date. The stack has left the bags
  by the answer: what was held is followed until the crusher closes.
- **The page** shows the last coefficient and its age or "unknown", how it moved, and the real gain. It ranks those to buy, craft, hold, and, new, to farm: 219 of 4,140
  equipments are dropped, nearly all only near their own level, so the character's level is asked of each drop.
- **Not done**: a crush by the bot. Opening the crusher, putting an item and validating were never captured.

## D719: Prices are kept by game server

*2026-12-31.*

- One book held every server's prices together: a character of another server overwrote them, and a file to share could not say whose they were.
- The server is the one the client chose in the connection phase (`ServerSelectionRequest`), carried by `GameAccount.ServerId`. The database keys the days and the readings by
  it; what was kept before is of server 0, still shown for its seven days, never given to anyone.
- The prices shown are the last server's entered. Two servers played at once share one view: accepted, said here.

## D720: Prices and coefficients are shared by a file, and believed as far as they agree

*2026-12-31, the owner's choice.*

- **Compared**: Cloudflare Workers with D1 (free up to 100,000 requests a day, little upkeep, the one advised), a rented server (about 5 euros a month, updates and
  security to look after), Supabase (free, paused after a week idle), and no service. The owner chose **no service**: a file given by hand. No account, no cost, nothing
  automatic. The file's entries are what a service would carry, were one added.
- **The file** is JSON: `server, item, lot, price, date` and `server, item, percent, date`, the dates to the hour, the readings of the last seven days and the crushes of the last
  thirty. No account, character, map or ticket: a test reads the names of its members. What others gave is not given again, or one reading would count as several.
- **Nothing happens without a click.** What is imported is kept in `shared`, beside the database, a file for each source, replaced by the next of the same name.
- **A file is not trusted**: 32 MB at most, positive prices, lots of the game's four sizes, no date to come nor older than its use.
- **Against false prices**: the player's own reading first; then others', between a tenth and ten times the game's average, which the server itself says. Without an average, two
  sources at least. Of three or more, those three times off the middle one go; two that contradict each other say nothing. What the bot pays at most stays on the game's
  average (D702).
