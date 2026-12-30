# What a run brings, the bank sold from the house, the placement of a profile and the prospecting (D697 to D700)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D697: A run counts what its fights gave, and keeps it once over

*2026-12-30, the owner's report: a zone at 1,000 kamas an hour, while its bags held half a million of drops.*

- **Cause.** An activity said its items itself, and a behavior (any profile started from the app) lost its activity before the run's last
  record, which then wrote an empty list over them. Dungeons and quests never said any. 23 of the owner's 31 sessions of five wins or
  more held no item.
- `RunFights` adds up the items of every fight, whoever started it; `ActivityRun.Items` is that and what the activity gathered. A behavior
  adds up the statistics of the activities it played and gives them still once over.
- **A session of five wins and no item** is one whose loot was lost: it counts no more as measured (`RunRecord.IsLootUnknown`).
- A zone says apart, by the hour, the kamas of its fights and the worth of its items.
- **Rejected**: reading the bags before and after, which a bank, a sale or a trade in between makes wrong.

## D698: The bank and the haven bag are sold from the auction house

*2026-12-30, the owner's ask. Supersedes D651 for the way, which stays as a fallback.*

- The client's buttons under its sale send `InventorySourcesRequest`; the server lists the bags', the bank's and the haven bag's stacks
  together, each with its places, and `AuctionSellRequest` takes any of them. Measured (client-game.md), mapping format 39.
- `SellSettings` names three sources: the bags, by default, the bank and the haven bag. `FromBank` keeps its key: a profile saved sells its
  bank the new way.
- Only the first house is visited to know what the places hold; the next ones are, when what it showed belongs there.
- **A house that does not answer** leaves the bank to D651's rounds, and the report says so.
- `CharacterState.Inventory` holds the bags' own objects alone. It took the bank's for carried ones whenever the player had the buttons
  on, which the pods, the deposits and the goals then counted.
- A stack of the bags and the bank under one id is left alone when the bags are not to be sold: the server chooses where it takes from.

## D699: A profile says where it places the character, and the companion follows the same rule

*2026-12-30, the owner's ask. Completes D620.*

- `PlacementChoice`, "as in Settings" by default, in the five activities whose fights the AI plays. A follower takes its master's.
- The companion is placed after its master and before the readiness, by the same rule, with the request that names the fighter it places.
  Judged, it is moved only once the server listed its spells: there is nothing to judge a cell by before.
- **Not measured.** No capture holds a companion. The request's field for the fighter is known, whether the server takes a companion's id in it is
  not: refused or unanswered, the companion stays where it is, the journal says so and the fight goes on.

## D700: The odds of a drop follow the prospecting as measured

*2026-12-30, the owner's ask: check the formula on the real loot, then use it everywhere.*

- **Measured** on 3,883 fights won alone, 27,000 drops of monsters and grades known, by maximum likelihood:

  | Prospecting | Chance times | Between | The formula had |
  |---|---|---|---|
  | 106 | 1.10 | 1.06 and 1.13 | 1.06 |
  | 165 | 1.27 | 1.26 and 1.28 | 1.65 |

- **One object a monster at most** for each of its drops: 15,570 for 15,586 expected where the odds pass one.
- The bonus of a challenge won for the drops, and the one the fight's end names (its seventh field, 0 to 120), multiply the odds in full.
- `DropOdds` holds it, for the farming's estimates and for `DropPlanner`, which left the prospecting out: with the limit of one object, it
  weighs more for a rare drop than for a common one. The estimates of a character of much prospecting go down.
- A fight for items says the fights left, their time at its own pace, and the prospecting counted; the editor says it before the start.
- **Known limit**: a line through two prospectings. A third, over 200, would tell whether it bends.
- **Rejected**: counting the challenges' bonus in the estimates, which depends on the profile and is not known before the fight.
