# Defeats told, and whose each fight setting is (D803 to D805)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D803: The detail of a fight is kept of the defeats, and of the dungeons' fights

*2027-01-01.*

- Measured on the owner's history: 24 defeats among 7,077 fights. Keeping every fight would keep what nobody reads.
- `FightState` counts, as the messages come, the blows the character's team took and its deaths, its summons' left out; `FightReport` is made as the fight ends, and only its sums by round, striker and target are kept.
- A defeat is kept for good; a dungeon's fight won for 30 days, long enough to tell how its room usually goes.
- The round, the deaths, the life left and the spells not back are the server's words. A fight the bot did not see begin says no life at its start, rather than a guess.

## D804: What may explain a defeat is a supposition, and says so

*2027-01-01.*

- Six of them, each drawn from one figure: begun under 80 % of its life, half of it lost in one round, one monster among others for 60 % of the damage, 60 % or more of the enemies' life left, 15 % or less left, and half as long again as the same room's fights won, once three are known.
- They are shown apart, under their own title, and nothing is changed by them: no setting moves from a supposition.
- Two bots of one fight tell it once on the page.

## D805: A character's own fight settings stand between the host's and the profile's

*2027-01-01.*

- Three levels, no more: the settings, the character, the profile. `FightChoice` holds what the character sets, null for what it inherits; an emptied list of spells is a choice, written `none`.
- It is read and written as the host's other settings, under `Fights:Of:<account>:<character>`, and the next fight reads it.
- The character's page says of each value whose it is. The challenges are the profile's alone, as before.
- The companion's own placement and turn are left out until a fight with one is measured (M-12).
