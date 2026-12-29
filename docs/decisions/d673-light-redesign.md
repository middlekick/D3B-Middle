# The light redesign, the check and the reasons (D673 to D676)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D673: Why a run ended is kept, not only shouted

*2026-12-30, the owner's ask after the audit: 32 runs of 118 had no end, and a failure's reason was gone with its toast.*

- **The reasons.** `ActivityRun.Reasons` gives why it ended (stopped by hand, on schedule, by the player's hand, a disconnection, a
  fight, the activity's own words), then its restarts and their last cause. `RunRecorder` adds the run's last warnings, eight at
  most, and `RunRecord.Reasons` keeps them as formats per language and values, so that they are said in the app's language later.
- **A run cut short.** A run without an end belonged to an app closed or killed: `RunBook.CloseAsync` ends it as the database opens
  again, stopped, its last moment as its end, "D3B was closed" as its reason. It is no longer shown as going on.
- **Shown** under each session of the statistics and of the home page, amber only when the run failed.

## D674: The character is looked at before it leaves

*2026-12-30, the owner's ask.*

- `Departure.Check` says, for a character, an activity and its settings: the kamas for the zaaps (under 1,000 is few), the load
  (90 % is full), the life under half, a soul stone when souls are captured, the dungeons' keys and levels, the professions'
  levels of the resources listed, and whether any map of the zone is reached (`WorldPathfinder.TryFind` from the settings'
  preview). Each problem says what to do about it.
- **It never forbids.** What is missing may be on its way, and what the server did not list yet is not said. The home page shows
  the lines before the start; any start, from anywhere, says the problems alone in a toast.
- It runs off the window's thread: a way across the world may take a moment.

## D675: The home page is where an activity starts, and the menu says its names

*2026-12-30, the owner's ask: a light redesign, simpler to understand. The mock-up was agreed on the same day.*

- **"What do you want to do?"** Six cards (farm, gather, dungeons, quests, treasure hunts, sell). A card opens one panel: the
  character, the profile, the check of D674, and one button, "Start on X". "New" makes a profile that keeps from the one chosen
  every rare setting, the bank, the care, the zaaps: they are settled once. The quests open their own page.
- **The characters' cards** say what the character does, for how long, what it earns by the hour, and why it failed, with play,
  pause and stop. **The last five sessions** follow: how long, the fights, the kamas, the dearest items, the reason of the end.
- **The menu** names every page. The studio opens on the home page with the side bar hidden; tabs left open still come back.
- **The advanced mode** (`StudioLayout.AdvancedTools`, D513) also shows the world, and on the home page what makes a route or a
  zone and the assets changed last. Nothing was removed: the search and the menus still reach all of it.
- This replaces D531's empty start and the unnamed icons of D513.

## D676: A form opens on what matters, and starts from its page

*2026-12-30, the owner's ask. A fight's form had some twenty settings in view.*

- **One button for the rare ones.** "More settings (21)" shows every category's rare settings at once, and says how many differ from
  the model; the folds of each category (D415) are gone. A category with nothing in view hides until then. A rare setting with a
  problem still shows by itself.
- **What is rare.** Each module keeps in view what to do, where, and the challenges: at most seven settings. The bank, the care, the
  captures, the mule and the limits are marked `Advanced()`.
- **"Start on X"** on the profile's page saves it and starts it on the character chosen, or else the first connected.
