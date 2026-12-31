# What is owned, by server, and never guessed (D746 to D749)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D746: The lots on sale are read from the house itself

*2026-12-31.*

- Opening a house to sell lists every lot of the account there, with its id, item, count, price and time left (`AuctionSaleOpenedEvent.lots`, mapping format 45). A lot added, repriced (it changes its id) or gone has its own message; one sold while the house is closed is told by text 65 alone.
- `StockLearner` keeps them in `StockBook`. **Replayed on the captures**: 36 lists of 38 were what the house showed at its next opening, two off by one lot of the same price among several. The oldest of those alike is taken as the one sold.
- The house's tax is 2 % of the price asked, paid when the lot is put: it is said, not taken off.

## D747: A stock is a place, an account, a server

*2026-12-31.*

- **Measured**: the bank, the haven bag's chest and the lots are the same for every character of an account on a server; the bags and the equipment are each character's. A shared place is kept once, without a character.
- The bank an auction house lists beside the bags stands for the bank read; a place it lists nothing of is not said empty.
- `BankLedger` told two servers' banks as one: it is now by account and server. A bank kept before stands for any server until one of the account's is read.
- `BreedingLearner` took the haven bag's and the guild's chests for the bank: a storage's content is now told by the exchange that opened it.
- Replayed: 81 banks opened again held what the book said, none otherwise.

## D748: A day's wealth tells the gains from the prices

*2026-12-31.*

- One row a day and server in `Wealth`: the kamas, the objects and the lots at that server's prices, written as the day goes.
- The change since the day kept before is told in three: what the prices moved of what was already owned, what D3B only discovered (a place opened for the first time, an item without a price until then), and the rest, which was really gained or lost.
- Only the last days keep their detail: the older ones keep their figures.

## D749: The wealth has its page, one server at a time

*2026-12-31.*

- The kamas of two servers are never added: the page shows one, the last played first.
- A place never opened is « unknown », one not seen for 7 days is « old », an item without a price is counted aside. The guild's chest shows, and is not counted.
- An item's search says how many each place holds, when it was seen, and what it is worth. What is reserved comes with the protections.
