# What D3B keeps is backed up, and a budget holds for the whole run (D731 to D735)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D731: A purchase budget is the whole run's

*2026-12-31.*

- A step repeated in a sequence makes a new activity at each pass, and each started from the whole budget: three passes could spend three times what the player allowed.
- `ActivityRun.Spent` counts the kamas of the run; `AuctionBuyer` takes the greater of its own and the run's from the budget. A simulation spends nothing.

## D732: The database, the project and the settings are backed up as one, and put back at a start

*2026-12-31.*

- **Before**: a migration ran on the only copy of the database, and the profiles were never in the same place as it.
- `BackupStore` (`D3B.Storage.Backups`) writes a zip in `backups`, beside the database: `d3b.db` by SQLite's own backup, `studio`, `shared` and `app.json`. **Never a capture nor a journal**: a capture holds the login ticket.
- A backup is read back from its archive and checked by SQLite before it takes its name. One that fails leaves no file, and is said.
- **When**: once a day while D3B runs, before any migration (which does not run without it), on demand, and before a restoration.
- **Kept**: seven days, then the last of each of four weeks; three made before a version, three before a restoration; those asked for, always. A second folder, none by default, gets a copy.
- **Put back** at the next start, before anything is open: what is there is backed up, then held aside, then replaced; a failure puts it back. A damaged database cannot be backed up: its files are kept in `damaged-…`.
- **A database a later version changed** is left untouched, with the reason; so is one SQLite finds damaged. Test 28 and older do not have this check.

## D733: The app's settings are written whole, and the ones before are kept

*2026-12-31.*

- `app.json` was written in place, and one unreadable gave D3B's own settings without a word: a protection could be lost in silence.
- It is written beside, then put in place of the last, kept as `app.json.previous`. Unreadable, it is copied to `app.json.unreadable`, the previous one serves, and the settings say it.

## D734: The player keeps captures from the retention

*2026-12-31.*

- Captures leave after 7 days or 1 GB. « Keep the last 24 h » copies them to `kept`, in the captures' folder, which the retention never reads. They hold the login ticket: the row says so.

## D735: A new page is checked at three sizes in three languages

*2026-12-31.*

- `Layouts.Cut` (tests) draws a page at 960 by 600, 1280 by 800 and 1440 by 900, and names the buttons cut or out of the window. The settings came first: the client folder's row left the window at 960, and no longer does.
