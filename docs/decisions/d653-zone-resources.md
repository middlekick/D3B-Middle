# What each map of a zone gives (D653)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D653: The zone editor shows what each map gives, and keeps the maps of a chosen resource

*2026-12-29, at the owner's ask: choose map by map, so that a character does not walk a whole sub-area for nothing.*

- **What a map gives** (`MapStocks`): what a bot saw there, else what its elements' graphics foretell (D138), one element
  counted once. An element of a graphic never learned is counted as unknown, neither hidden nor guessed. Measured on the
  owner's host: of 37,566 elements on 8,599 maps of the world, the graphics learned tell 74 %.
- **On the map**: each square of the zone's sub-areas has its number, white when seen, amber when foretold, a gray question
  mark when only unknown elements are left; dots from afar. The line under the pointer names the resources.
- **In the properties**: the resources of these sub-areas, the most elements first. A click shows one's maps alone, several at
  once if wanted. "Keep only its maps" names the maps that give it, in place of the sub-areas, and "Add its maps" adds them;
  each is one change to undo. With none chosen, they take any resource.
- **It fills itself**: a graphic is learned on any map a character enters, a map's elements on those a harvest goes through;
  the counts are read again when the zone is opened or selected.
- **Rejected**: a list of positions from a site, which would be data the host cannot check.
