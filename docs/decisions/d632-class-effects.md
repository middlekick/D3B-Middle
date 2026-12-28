# The effects classes build their turns on (D632)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The effects' engine it
extends is [D187](d176-d208-step-9.md), the one AI of every class [D244](d209-d252-step-9.md), the easy challenges
[D466](d466-fights-challenges-easy.md).

## D632: The AI imagines halos, mirrored teleports, thefts, dolls and shares of life, a cast's own boosts before its blow, and a line that stops at the cell cast on

*2026-12-28, outside the roadmap's steps, asked by the owner of this copy: an AI playing most classes better, no script per class,
each spell taken for what it does, in the fight and for its challenges.*

- **Why.** An audit of the pack of 3.8.4.9 listed, for each class's 22 spells, the effects the engine did not foresee: from 3 spells
  (Steamer) to 18 (Xélor, Huppermage). What a spell did there was worth nothing to the judge.
- **Halos and counters.** `ICH`, `HCH` and `Ct` are read (`TargetMask`, `Halos`), and a mask is no longer cut at the commas inside
  braces, which had made every such mask unknown. Measured on two captures of a Bellaphone, 561 casts of 561: in the halo is at most
  its size away from its bearer. The server never sends the counter's changes; two states tell the least and the greatest size, the
  only ids named, as D465 names the lance's.
- **A line from the caster** with `StopsAtTarget` stops at the cell cast on, not at the first fighter as D187 had it: of Foulée
  Rubiconde's enemies on the line, the 69 before that cell were hit, the 126 past it never. It holds for Brancard, Traversée,
  Balestra, Kyrja and Jormun too, not measured.
- **A cast's own boosts** count in the blows after them (`Imagination.Raised`), while whom its effects reach is asked before the cast.
- **New kinds**: teleports mirrored by the target, the caster or the cell cast on (1104 to 1106), with `T` for the fighters that changed
  places; thefts of AP, MP, range and characteristics (77, 84, 266, 268, 269, 271, 320); a summon in its target's place (405, 2796);
  shares of the caster's life dealt or given (85 to 90); damage of the worst element (2832); heals received by a share (1159) and a
  spell's base heal raised (2935). From the pack's texts and the references: no capture holds a Xélor, a Sadida, a Sram or a Huppermage.
- **Challenges in dungeons.** `DungeonSettings` has the hunt's two settings, with its defaults: the easy ones, for drops.
- **Measured**, each of 2,434 casts imagined then compared with what followed: the damage's error summed 47,908 before, 28,998 after;
  the error on the allies' life 15,991, then 5,752; the caster's power wrong 606 times, then 42; the halo's size 779, then 54. A turn's
  search takes 46 ms at the median instead of 38.
- **Not made**: the previous position's teleports (1100), whose rule for a walk no capture tells; the triggering target (`O`); effects
  waiting for a blow or a turn's end; cooldowns changed by a cast (1036, 1045); eroded life (1092, 1118); effects shortened (1075).
