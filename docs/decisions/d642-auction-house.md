# Selling in the auction houses (D642)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The first part of the
roadmap's step 11.

## D642: An activity sells what the bags hold in the auction houses, each lot at the lowest price shown for its size

*2026-12-28, asked by the owner of this copy: sell the resources and the consumables, « en fonction du lot vendre au même prix ».*

- **Measured** on the owner's own visits of the day, client 3.8.4.9 ([client-game.md](../client-game.md), "The auction house, sold
  in"): 210 lots asked, 205 on sale, 5 refused by a full house, 201 of them at exactly the lowest price shown.
- **How.** `SellActivity` goes to the nearest resources' house, then the consumables', whose maps are the client's world map's
  hints. It opens the house, turns it to sell, asks each item's prices once and sells its stacks, the largest lots first. A profile
  chooses the houses, or types and items; what stays, by type, by item and by number; the smallest lot; a dry run.
- **The guard.** A lowest price may be a mistake or a trap. A lot goes at half its objects' worth at the game's average price or
  more, a setting, and at ten times that worth or less, a constant, as the tax is taken on the asked price at once. Of the 96
  items priced, 6 had a size under half.
- **The dungeons' keys** are left out unless the profile says otherwise: the bot's own dungeons use them.
- **The client's own leaving is withheld** while the house turns to sell. The turning ends the buying exchange, and the client
  leaves by itself an exchange it did not ask to end (D81), which would close the sale just opened. `BotActor.WithholdsLeaving`
  holds it from the request until the client showed the sale, through D367's `IRequestWithholder`.
- **Mapping format 32**: eight messages, `auctions.proto`, 285 messages and 565 fields, audited without failure. No release of
  D3B's holds it: a build of this copy embeds its own.
- **Rejected.**
  - One kama under the lowest price: the owner sells at the same price.
  - The cheapest unit price across the sizes: the owner asked for the size's own.
- **Left**: selling what the bank holds, changing the price of a lot unsold, and collecting; no capture shows the last two. Tested on
  the fake game, and the day's capture replayed through the state; not seen in game, the withheld leaving above all.
