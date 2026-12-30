# Radiant Primordial Hive Queen Birthing (port)

Port of *Radiant Primordial Hive Queen Birthing* (Workshop 3785575546). The original's data (`RadiantHiveBirthing.mod`: the Radiant worker,
soldier and prince templates, the Praetorian race, the queen race renamed *Primordial Hive PrimoQuen*) arrives with it as a required item;
it needs *Radiant Primordial Hive* (2545328388). The code is shared with the Dark and UWE hive birthing ports (`mods/HiveBirthing`).

- **GIVE BIRTH** (`UiRegistration.AddScreenControls("inventory", "ArrangeButton", Left)`): a button in a living player Primordial queen's
  inventory window at the original's window-relative x 0.52 (width 0.22), with ARRANGE moved right from 0.6615 to 0.7615 for her
  (`AddScreenOverrides`, `Bounds`), captioned TOO HUNGRY below 1.30 hunger (shrunk to 0.5 at least when too narrow). A click opens a popup
  (`Kenshi_FloatingPanelSkin`, 186 x 100, rows 24 high every 30 from 8): *RADIANT WORKER (130)*, *RADIANT SOLDIER (230)*, *RADIANT PRINCE
  (230)*, each enabled while her hunger covers it. A row spawns the newborn into her squad 2 units along +X
  (`PopulationSystem.SpawnIntoPlayerSquad`, past the size caps; rings 12-45 round her when that point is not walkable), takes the cost, knocks
  her out for 10 s, sets the newborn's hunger to 1.75 and knocks it out for 600 s. *Open editor on birth* (on) opens the character editor on
  the newborn.
- **Verified** (the original's shipped source, matching its DLL's strings): the name pool is the race name, the template's name and the
  character's name, lower-cased; a queen's pool contains `queen`, `quen`, `mother` or `princess` and none of `worker`, `soldier`, `drone`, or
  `prince` outside `princess`; the button shows when it also contains `primoquen`, `primordial queen` or `radiant queen`. Costs 1.30 / 2.30 /
  2.30 raw hunger from `12-` (worker), `11-` (soldier), `10-RadiantHiveBirthing.mod` (prince); queen KO 10 s, newborn KO 600 s and hunger
  1.75; spawn at the queen + (2, 0, 0) into her platoon and faction; popup 12 left and 4 up of the pointer, kept on the screen, hidden after
  more than 30 frames with the pointer off it once it has been on it (120 before); layout constants as Queen Birth's. Log prefix
  `PrimoQueenBirth`.
- **Verified** (record dump of the Workshop `RadiantHiveBirthing.mod`): it defines `10-` *Radiant Hive Prince*, `11-` *Radiant Hive Soldier*,
  `12-` *Radiant Hive Worker* and race `13-` *Primordial Hive Praetorian*, renames race `5011714-Radiant Ancient Hive.mod` to *Primordial
  Hive PrimoQuen*, and depends on `Radiant Ancient Hive.mod`.
- **Deliberate**: the popup opens no higher than her inventory window's bottom edge. Meitou gives a press inside an open window to the window
  before the overlay, so a row over the window (the worker's, opened at the pointer) took no clicks (Observed). The strip from the pointer
  down to the popup counts as on it, so it starts hovered, as the original's does round the pointer.
- **Deliberate**: the hide rule also needs as many 60ths of a second as frames (a high frame rate hid it too soon); nothing is paid unless the
  newborn appears (the original pays and knocks her out first); kinds without a template are not offered; the button and ARRANGE's move show
  only for a living player Primordial queen (the original moves ARRANGE for any queen, leaving a gap); the editor is a Mod setting (always
  opened there).
- **Observed** (2026-12-04, Meitou 0.26.3 nightly, new game with Dark Hive, Radiant Primordial Hive, both originals' data and both ports,
  Queen Fayane `5011722-Radiant Ancient Hive.mod` spawned into the player squad): the button shows for her only, ARRANGE moves right; the
  popup opens below the window and stays open with the pointer on the button; the worker and prince rows each gave birth to a Primordial
  Hive drone in her squad, knocked out, with the editor open on it; after the prince the button read TOO HUNGRY (3.00 - 2.30).

## Shared co-op

Install matching builds on the server and clients. The server validates squad control, spawns the newborn and charges the queen. Automatic newborn editing is single-player only. Separate clans are unsupported.

## Missing

- Nothing beyond the deliberate differences above.
