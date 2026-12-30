# UWE Hive Queen Birth (port)

Port of *UWE Hive Queen Birth* (Workshop 3783836117). The original's data (`UWE Hive Queen Birth.mod`: a worker, soldier and prince template
for each of eight queen lines, the *5 Queens* and *A Loner Hive Queen* starts, the Western, Southern, WestSouth and Mother Of All queen races,
the Mist Mother's recruiting dialogue) arrives with it as a required item; it needs *Universal Wasteland Expansion* (2142406806). The code
is shared with the Dark and Radiant hive birthing ports (`mods/HiveBirthing`).

- **GIVE BIRTH** (`UiRegistration.AddScreenControls("inventory", "ArrangeButton", Left)`): a button in a living player queen's inventory
  window at the original's window-relative x 0.52 (width 0.22), with ARRANGE moved right from 0.6615 to 0.7615 for her
  (`AddScreenOverrides`, `Bounds`). An organic queen's reads TOO HUNGRY below 1.00 hunger; a mechanical one's LOW OIL below 50 blood. A click
  opens a popup (`Kenshi_FloatingPanelSkin`, 176 x 100, rows 24 high every 30 from 8) with her line's three rows, each enabled while she has
  its cost. A row spawns the newborn into her squad 2 units along +X (`PopulationSystem.SpawnIntoPlayerSquad`, past the size caps; rings
  12-45 round her when that point is not walkable), takes the cost, knocks her out for 60 s, sets the newborn's hunger to 1.75 and knocks it
  out for 600 s. *Open editor on birth* (on) opens the character editor on the newborn.
- **Verified** (the original's shipped source, matching its DLL's strings): the name pool is the race name, the template's name and the
  character's name, lower-cased; a queen's pool contains `queen`, `princess` or `mother` (no drone exclusion). One containing `mechanical`
  pays blood ("oil"): *WORKER DRONE (70 OIL)*, *SOLDIER DRONE (100 OIL)*, *HIVE PRINCE (100 OIL)*; the others pay raw hunger 1.30 / 2.30 /
  2.30: *WORKER DRONE (130)*, *SOLDIER DRONE (230)*, *HIVE PRINCE (230)*. Her line is the first her pool contains of `mother of all`,
  `midland`, `northern`, `mechanical`, `mist`, `westsouth` or `west south`, `western` or `west `, `southern` or `south `; otherwise
  WestSouth. Templates (worker / soldier / prince, `<n>-UWE Hive Queen Birth.mod`): WestSouth 10 / 11 / 12, Midland 13 / 14 / 15, Northern
  16 / 17 / 18, Mechanical 19 / 20 / 21, Mist 22 / 23 / 24, Western 34 / 33 / 32, Southern 37 / 36 / 35, Mother Of All 41 / 40 / 39. Queen KO
  60 s, newborn KO 600 s and hunger 1.75; spawn at the queen + (2, 0, 0) into her platoon and faction; popup 12 left and 4 up of the pointer,
  kept on the screen, hidden after more than 10 frames with the pointer off it; layout constants as Queen Birth's, and its button widget
  is named `QueenBirthButton`, as Queen Birth's. Log prefix `QueenBirth`.
- **Verified** (record dump of the Workshop `UWE Hive Queen Birth.mod`): the 24 template ids above are CHARACTER records named for their line
  and kind (e.g. `34-` *Birth West Worker Drone*, `39-` *Birth All Prince Drone*); it depends on `gamedata.base`, `Newwworld.mod`,
  `Universal Wasteland Expansion.mod`, `Dialogue.mod` and `rebirth.mod`.
- **Deliberate**: the popup opens no higher than her inventory window's bottom edge. Meitou gives a press inside an open window to the window
  before the overlay, so a row over the window (the worker's, opened at the pointer) took no clicks (Observed with the Dark and Radiant
  ports). The strip from the pointer down to the popup counts as on it, so the 10 frames start once the pointer leaves both, as the
  original's start once it leaves the popup round the pointer.
- **Deliberate**: the hide rule also needs as many 60ths of a second as frames (10 frames alone are 70 ms at 140 fps); nothing is paid unless
  the newborn appears (the original pays and knocks her out first); kinds without a template are not offered; the button shows only for a
  living player queen (the original: the selected character's window); the editor is a Mod setting (always opened there).
- **Not tried in game** (Universal Wasteland Expansion not installed): the shared code is the Dark and Radiant ports' (Observed there).
  **Unknown**: whether a mechanical queen's blood in Meitou has the original's 0-100 range.

## Shared co-op

Install matching builds on the server and clients. The server validates squad control, spawns the newborn and charges the queen. Automatic newborn editing is single-player only. Separate clans are unsupported.

## Missing

- With the Queen Birthing port also on, a queen both take (a race name containing `Queen`, e.g. *Western Hive Queen*) would show two
  buttons and ARRANGE would move twice; the originals share the widget `QueenBirthButton`, so one button shows there. Not tried.
