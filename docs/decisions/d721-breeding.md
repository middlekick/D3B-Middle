# The breeding: the crossings, the mounts owned and what to do next (D721 to D724)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D721: The mounts, their crossings and the paddocks' figures come from the client

*2026-12-31, the owner's ask: choose a mount, know its crossings, what they take, how long and how much.*

- Pack format 27 adds `mounts/catalog`: 306 mounts of three species with their generation, 382 pairs that give them, 120 paddock fuels and the four tiers of a gauge (80,000, 140,000,
  180,000 and 200,000, for 10, 20, 30 and 40 points a beat).
- **Read in the client, not taken from Dofus 2**: six paddocks of ten mounts, two gauges at work at once in each, a gauge of a mount full at 20,000; to mate, a male and a female of one
  species, neither sterile nor senile, love, maturity and endurance full; to clone, two sterile mounts of one species and generation give one that breeds again.
- **Not in the client**, so said as estimates: a beat of ten seconds, and the chance of a birth, about 30 % and more with the parents' levels. Both come from players' guides of an earlier
  version. The chance is a setting of the page: the game shows it before a mating.

## D722: The plan counts from the mount wanted down to the wild ones

*2026-12-31.*

- `BreedingPlanner` goes down the generations: each mount lacking is born of its cheapest pair, a wild one is caught. It subtracts what is owned, sterile mounts counting for half when cloning is on.
- The duration is the paddocks' only: turns of ten mounts, three gauges at two a time. The cost is the fuels at the game's average price, the nets, and the mounts bought if told to. Filling a gauge
  up to a higher tier is counted with the fuels of the tiers below.
- **Pessimistic on purpose**: a young that is not the one wanted counts as lost, though it is often useful elsewhere. The page says it.
- **Not counted**, and said: the time to move the serenity, and that males and females must meet.

## D723: The mounts are read as the stable, the paddocks, the bags and the bank are opened

*2026-12-31.*

- **The messages** of the stable and the paddocks are named by the public protocol of the same build (AerafalDev/Dofus-Protocol, MIT); mapping format 43 pins them. **No capture holds a paddock**: this reading is not
  seen in game.
- **Mounts held as items were measured**, on fifty readings of the owner's captures: effect 3829 is the sex, 3831 the serenity, 3833 to 3835 the three gauges. Which gauge is which is not known.
  The client names 3830 "Fertile"; it leaves 3832 and 3836 without a text, and each item had one or the other. They are read as sterile and senile **by their order only**. None was fertile.
- An item is counted, and is to be put in the stable before anything else, since only there are its gauges told apart.
- What was read is kept by account in the table `Stables`, and forgotten when another game server is entered.

## D724: The page says what to do next and when, and acts on no paddock

*2026-12-31.*

- `BreedingAdvisor` lists the tasks: open what was never read, mate, clone, put in the stable, put in a paddock, which two gauges to activate, when to come back, what to catch.
- **D3B sends nothing to a paddock.** Its requests were never captured, and a wrong cloning loses a mount. Once a paddock is used by hand with D3B open, they can be written.
- **No mount is bought by the bot**: an auction's offers, as D3B reads them, hold a price and no state, so a fertile mount cannot be told from a sterile one. The page may count on
  purchases in its estimate, which is off by default.
- Three buttons make profiles: catch the wild mounts of the species where they live, craft the nets and fuels lacking, buy them. A purchase stays off until allowed in the profile (D702).
- A capture may end once no fitting net is carried (`StopWithoutNet`, off by default, on in the profile the page makes): it went on fighting for nothing.
