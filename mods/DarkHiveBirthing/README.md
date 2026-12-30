# Dark Hive Queen Birthing (port)

Port of *Dark Hive Queen Birthing* (Workshop 3786129514). The original's data (`DarkHiveBirthing.mod`: the Dark worker, soldier and prince
templates, the Dark Hive queen race renamed *Dark Hive DQuen*, the Dark Queen's dialogue) arrives with it as a required item; it needs
*Dark Hive* (1909887188). The code is shared with the Radiant and UWE hive birthing ports (`mods/HiveBirthing`).

- **GIVE BIRTH** (`UiRegistration.AddScreenControls("inventory", "ArrangeButton", Left)`): a button in a living player Dark queen's
  inventory window at the original's window-relative x 0.52 (width 0.22), with ARRANGE moved right from 0.6615 to 0.7615 for her
  (`AddScreenOverrides`, `Bounds`), captioned TOO HUNGRY below 1.30 hunger (shrunk to 0.5 at least when too narrow). A click opens a popup
  (`Kenshi_FloatingPanelSkin`, 186 x 100, rows 24 high every 30 from 8): *DARK WORKER (130)*, *DARK SOLDIER (230)*, *DARK PRINCE (230)*, each
  enabled while her hunger covers it. A row spawns the newborn into her squad 2 units along +X (`PopulationSystem.SpawnIntoPlayerSquad`, past
  the size caps; rings 12-45 round her when that point is not walkable), takes the cost, knocks her out for 10 s, sets the newborn's hunger to
  1.75 and knocks it out for 600 s. *Open editor on birth* (on) opens the character editor on the newborn.
- **Verified** (the original's shipped source, matching its DLL's strings): the name pool is the race name, the template's name and the
  character's name, lower-cased; a queen's pool contains `queen`, `quen`, `mother` or `princess` and none of `worker`, `soldier`, `drone`, or
  `prince` outside `princess`; the button shows when it also contains `dquen`. Costs 1.30 / 2.30 / 2.30 raw hunger from `12-` (worker), `11-`
  (soldier), `10-DarkHiveBirthing.mod` (prince); queen KO 10 s, newborn KO 600 s and hunger 1.75; spawn at the queen + (2, 0, 0) into her
  platoon and faction; popup 12 left and 4 up of the pointer, kept on the screen, hidden after more than 30 frames with the pointer off it
  once it has been on it (120 before); layout constants as Queen Birth's. Log prefix `DarkQueenBirth`.
- **Verified** (record dump of the Workshop `DarkHiveBirthing.mod`): it defines `10-` *Dark Hive Prince*, `11-` *Dark Hive Soldier*, `12-`
  *Dark Hive Worker*, renames race `5007287-Dark Hive.mod` to *Dark Hive DQuen*, and depends on `Dialogue.mod` and `Dark Hive.mod`. The
  rename keeps her out of the Queen Birthing port's rule (`Queen`, case-sensitive, in the race name).
- **Deliberate**: the popup opens no higher than her inventory window's bottom edge. Meitou gives a press inside an open window to the window
  before the overlay, so a row over the window (the worker's, opened at the pointer) took no clicks (Observed). The strip from the pointer
  down to the popup counts as on it, so it starts hovered, as the original's does round the pointer.
- **Deliberate**: the hide rule also needs as many 60ths of a second as frames (a high frame rate hid it too soon); nothing is paid unless the
  newborn appears (the original pays and knocks her out first); kinds without a template are not offered; the button and ARRANGE's move show
  only for a living player Dark queen (the original moves ARRANGE for any queen, leaving a gap); the editor is a Mod setting (always opened
  there).
- **Observed** (2026-12-04, Meitou 0.26.3 nightly, new game with Dark Hive, Radiant Primordial Hive, both originals' data and both ports, the
  Dark Queen `5007289-Dark Hive.mod` spawned into the player squad): the button shows for her only, ARRANGE moves right; the popup opens below
  the window; the worker and soldier rows each gave birth to a Dark Hive drone in her squad, knocked out, with the editor open on it; after the
  soldier the button read TOO HUNGRY (3.00 - 2.30).

## Shared co-op

Install matching builds on the server and clients. The server validates squad control, spawns the newborn and charges the queen. Automatic newborn editing is single-player only. Separate clans are unsupported.

## Missing

- Nothing beyond the deliberate differences above.
