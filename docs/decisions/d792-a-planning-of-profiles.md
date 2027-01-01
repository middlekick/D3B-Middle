# A planning of profiles (D792 to D798)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D792: A list of steps plays profiles, and no second system does

*2027-01-01.*

- The steps D640 gave get one more: play a profile, for so many minutes at most. A planning is a list that has such a step: the same file, the same editor, the same player. The lists made before open and play as they did.
- A list that plays profiles is not played from another list, and not within itself: a planning in a planning has no place on a day's line.

## D793: A step ends on its profile, its time or a condition counted from its own start

*2027-01-01.*

- The longest time is always set, two hours unless told otherwise, and the character finishes its fight, or its dungeon within an hour, before it goes on.
- The conditions offered gain the fights won, the fights lost and the kamas spent today. Won and lost count from the step's start, not the list's.
- A profile that ends at once is not started again and again: a minute passes between two turns.

## D794: Each step says what a failure does

*2027-01-01.*

- Try again then go on, go to the next step, or stop everything. A new try follows the same hourly limit as the restarts of a session: beyond it the step is given up, never repeated without end.

## D795: The place in the list is kept, and the day's line is reckoned

*2027-01-01.*

- Where each character is in each list is kept with its variables, with the hour each step began and ended: a planning cut by a stop, a restart or a crash is taken up at the step it was cut at, when the owner asks. Nothing starts by itself when the app opens.
- The line shows the hours that were, then the hours foreseen: the mean of the profile's last ten sessions that went to their end, never more than the step's longest time, which stands alone when nothing was measured.

## D796: Who stops is chosen: a character, its party, everyone, the app or the computer

*2027-01-01.*

- The stop planned says its five sizes apart, at an hour or once nobody plays. Everyone stops by default, and the computer is never chosen by itself.
- Once nobody plays means five minutes of quiet after something played: two profiles in a row are not an end.
- The computer's shutdown leaves a minute, in which a button takes it back. A stop at an hour outlives a restart of the app; one whose hour went by while the app was closed is forgotten, and a stop once everyone is done is not kept.

## D797: The day's report is the statistics' own

*2027-01-01.*

- Its figures are those the statistics reckon for that day. Below them: what went to its end, the problems still open, and what is left, which is the plannings cut and the profiles whose last session of the day failed.

## D798: Windows' notifications are off, and hide the names

*2027-01-01.*

- The alerts can also be said by Windows while the app is not in front, through the shell's own call: no package. Off until asked.
- A notification shows on a locked screen: the character's name is replaced unless the owner asks for it.
