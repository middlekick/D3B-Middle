# Harder challenges, the bosses' achievements, the enemies' summons left, the fights' length and the shields' worth (D633 to D641)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The easy challenges it
extends are [D466](d466-fights-challenges-easy.md), the dungeons' own challenges came with [D632](d632-class-effects.md).

## D633: A profile chooses easy, medium or hard challenges, a turn keeps several at once, and a dungeon plays for its boss's achievements

*2026-12-28, outside the roadmap's steps, asked by the owner of this copy: dungeons with or without the achievements, and more
challenges than the easy ones.*

- **Levels.** `ChallengePlay` gains `Medium` and `Hard`, each with those before it; `Easy` stays the default and keeps its 23.
  Medium: Imprévisible, Duel, Partage, Chacun son monstre, Conquérant, J'en ai fait un pin's, Les petits d'abord. Hard: Économe,
  Barbare, Blitzkrieg, Deux pour le prix d'un, Doume, Mains propres, Miroir, Intouchable. Not played: Contamination and Survivant,
  which ask nothing a turn can choose.
- **Barbare by its id**: its criterion, `Ma=1`, is that of every challenge the server alone judges.
- **Several at once.** Measured on 173 fights of the owner's captures: 28 held two challenges or more, up to four, and the AI played
  the first alone. A turn now searches a plan that keeps them all, at the price of their bonuses summed (`TurnChallenge.Together`),
  and when that is too dear adds them one by one (`FightPlay.PlanAsync`).
- **Achievements.** Categories 3 and 17 of the client's table. Measured on two bosses of the same captures: the server adds them by
  itself as the fight starts, beside the fight's own, with a bonus of 0. `DungeonSettings.Achievements`, off by default, plays for
  those whose criterion the AI reads, whatever the level, and those that name the boss (`CK#id`, `Ck#id`) or the effects never cast
  (`Ta=0,id`). They are kept at any price, but at none once the fight is judged risky, the character is under 40 % of its life, or
  three of its turns in a row took no life from the enemies: those two bounds are chosen, not measured. One won is not played for
  again while the activity runs.
- **Refused**: choosing among the challenges proposed. In 32 proposals of the captures the client answered at once by itself, and the
  challenge added was not always the one it named.
- **Not made**: a boss's riddles (`Ma=1`), the limits of turns and Solo, Duo or Trio, which hang on the team brought; the target of
  Imprévisible once dead waits for the server's next.

## D634: A profile may leave the enemies' summons for last

*2026-12-28, asked by the owner of this copy: the AI at times spends its turns on summons, which slows a farm.*

- `IgnoreSummons`, off by default, in the hunt's and the dungeons' profiles; a follower does as its master.
- **How.** `TacticWeights.EnemySummons` weighs what an enemy's summon costs, 0.1 with the option. Its threat is still feared whole and
  it is struck when nothing else is in reach: forbidding the blow would leave turns empty, and a summon that hits hard alive.
- **Not measured**: the 0.1, tested on the engine's fights only.

## D635: A session shows how long its fights last on average

*2026-12-28, asked by the owner of this copy, on the character's tab.*

- `RunFights.Average`, from the fight's context, its placement included, to its end. A fight already begun as the bot came is left
  out, for its beginning is unknown. It is not kept with the run's record, which would need a migration of the database.

## D636: A shield is worth the blows it takes, a tenth of a life point for what is left of it

*2026-12-28, reported by the owner of this copy: a Bellaphone of fire, 552 intelligence and -37 agility, casting air spells.*

- **What it was.** The blows were reckoned with the right characteristics, a debuff of the fight included. Of the air casts, most
  were Zéphyr for its shield, and the judge counted a shield as life won for good: at 1,562 life of 1,567, the enemy of 507 life six
  cells away, its 68 points beat Feu Sacré's 110 damage.
- **How.** `FightJudge.Held`: before the reply, the shield counts for the threat it takes; after it, the blows it took are life not
  lost and each point left counts for a tenth, so that one is still set with the AP nothing else wants.
- **Measured** on the 87 turns of two captures where the bot had cast air, planned again: 28 dealt over a tenth less than the same
  search without the air spells before, 11 after; 39 no longer cast air. The tenth itself is chosen, not measured, and no other
  class was replayed.

## D637: Opening an activity's given behavior starts a profile of it

*2026-12-28, reported by the owner of this copy: no way found to make a profile of the dungeons.*

- **What it was.** The dungeons have no preset, so that the Library shows them among what D3B gives as a behavior alone. Opening it
  said that its editor comes later with the canvas, though a given behavior has nothing to edit: it is played through a profile.
- **How.** `MainViewModel.OpenAsset`, which the Library, the search and the home go through, opens the new profile's dialog with
  that activity chosen (`ProfilesViewModel.NewPlaying`). The dialog, its list of activities and the dungeons' settings are unchanged.
- **Refused**: a preset for the dungeons. It would list none, and a profile without a dungeon does not start.

## D638: A profile may list the challenges it plays for

*2026-12-28, asked by the owner of this copy: some classes keep some challenges more easily than others.*

- **How.** `ChallengePlay.Chosen`, beside the levels, plays for `ChosenChallenges` alone, whatever their level; the hunt's, the
  harvest's and the dungeons' profiles hold the list, required once chosen, and a follower takes its master's. Its price stays that of
  the levels: a challenge is left when the fight is risky or when it costs more than its bonus pays.
- **What is offered**: the 38 challenges of the client's category 1 the AI knows, on 3.8.4.9 (23 easy, 7 medium, 8 hard), named by
  the client, each with its level (`FightChallenges.Choosable`, `SettingKind.Challenge`). A dungeon's version of one, category 9, goes by
  an id of its own and the same criterion, or the boss's name for Premier and Dernier: choosing the one plays for the other.
- **Not made**: a list proposed by class, which no measure backs yet.

## D639: A challenge is held to the fight's end, in a risky fight too, and Nomade minds the tackles

*2026-12-28, reported by the owner of this copy: Versatile often lost near the end; asked to mend the others with it.*

- **What it was**, read on the day's four captures:
  - A fight judged too risky as it began played for no challenge at all. 49 were: 40 won all the same, the winners' lowest life
    82 % in the median, and 6 of their challenges won for 44 lost, 4 of the 5 Versatile the AI lost among them.
  - The price was a share of what was left of the turn to gain, and the same on the last turn as on the first.
  - A challenge one plan left was left for the fight, though the server had not said it lost.
  - Nomade's criterion ends in `TT=0,0`, which was not read: a tackle loses it, 2 of 2.
  - A blow that ends the fight ends it there: 4 of 4 Nomade lost with movement points left, and 2 Zombie with none used, their walk
    planned after the blow. Where the fighter stands is not asked for then: 11 of 11 En ligne de mire won with no enemy left to see.
- **How.** A risky fight plays for its challenges at their plain price, under the prudent weights, and for none once the character is
  under 40 % of its life or the fight stands still (D633's limits). Else the price is over the share of the enemies' life left
  (`TurnChallenge.Nearing`), nine tenths of a turn's gain at most, chosen and not measured, and a share of what the turn gained from its start
  (`TurnGain`). A challenge left is weighed again once nothing else is worth doing, and at each turn. Nomade and Zombie walk before
  the blow that ends the fight (`IsWon`), Nomade never through a tackle (`Untackled`).
- **Measured** on the 674 starts of a turn with a challenge still running, before and after: 622 then 641 kept, and with under a third of the
  enemies' life left 96 then 107 of 111, for 0.6 % less gained a turn. In the risky fights' turns, 87 of 94 kept at the plain price.
- **Left as it is**: Statue, 11 of 21, and Zombie, 22 of 29. Lost as the fight begins, for standing still far from the enemies costs
  more than their bonus pays. Intouchable and Doume are lost on the enemies' turns, which no plan holds. Nothing of this was seen in game.

## D640: The challenges a profile lists are held at any price

*2026-12-28, chosen by the owner of this copy. Replaces the price D638 gave them.*

- **How.** `FightPlay.ChallengesOf` gives those of `ChallengePlay.Chosen` no price (`TurnChallenge.KeptThisTurn`), a fight judged risky or
  not, as it does a boss's achievements in a fight that is not. Pressed, the character under 40 % of its life or three of its turns in a
  row taking no life from the enemies, they are weighed as the levels' are, and in a risky fight not played for (D639).
- **What it costs**: slower fights, Statue and Zombie above all, which hold the character far from the enemies as a fight begins.
  Tested apart, not seen in game.

## D641: The enemies one cast kills die from the nearest to its cell, and one it nearly kills counts as one that may die

*2026-12-28, found on the owner's twenty dungeons of the day: Premier, Dernier and Tueur à gages lost by casts judged to keep them.
Replaces D497's reading that a cast killing the target with others is allowed, as the server may kill it first or last.*

- **Measured** on the day's six captures. Of the enemies one cast killed, summons left out, the nearest to its cell died first, 51
  pairs of 51, and as near, clockwise from the north-east, 32 of 32. It explains the 8 results of Premier a cast killing
  enemies gave, 2 won and 6 lost. The server says a challenge is lost before it says who died.
- An enemy the AI saw left with under a tenth of what the cast took from it died 16 times of 72; left with more, never, of 2,342. The AI
  reckons a blow's mean, the roll and the critical hit do the rest.
- **How.** `TurnChallenge.Cast` takes the cell cast on and puts the deaths in that order (`ReachOf`): Premier's target dies
  first, Dernier's last, Cruel's and Ordonné's by their levels. An enemy left within the margin (`RollMargin`) must be allowed to die
  too, for every challenge of the kills.
- **Measured** on the 152 starts of a turn with one of the five running, the plans judged by the rule above: 122 then 136 kept, for the same gain.
- **Left as it is**: an enemy foreseen dead that lives, 71 of 743; the deaths of a push, a poison or a bomb, taken in the same
  order. No result of Cruel or Ordonné with two deaths backs their order. Not seen in game.
