# Queen Birthing (port)

Port of *Queen Start with Birthing* (workshop 3777203526). The original's data (`QueenBirth.mod`: the Exiled Queen start, the worker template)
arrives with it as a required item.

- **GIVE BIRTH** (`UiRegistration.AddScreenControls("inventory", "ArrangeButton", Left)`): a button in a living player queen's inventory
  window at the original's window-relative x 0.52 (width 0.22), captioned TOO HUNGRY below the worker's cost; for her ARRANGE moves right from
  0.6615 to 0.7615 (`AddScreenOverrides(... "ArrangeButton" ...)` with `Bounds`: +0.1 of the window width, taken as ARRANGE's width / 0.22179). A click opens a popup at the pointer (12 left, 4 up, kept on the screen):
  *WORKER DRONE (130)*, *SOLDIER DRONE (230)*, *HIVE PRINCE (230)*, each enabled while her hunger covers it; it hides once the pointer has been
  off it for more than 10 frames (`AddFrame`) or its window closes (not arranged for 0.25 s). The popup is an overlay contribution on the
  `Popup` layer: a screen control is clipped to the rectangle beside its anchor, which cut it to the strip left of ARRANGE. The button takes
  ARRANGE's template font (`Kenshi_PaintedTextFont_Medium`, template `Kenshi_Button1`); the standard font cut GIVE BIRTH short. The caption's scale shrinks (to 0.5 at least) when the button, a share of ARRANGE's width, is too narrow for it (`UiFrameContext.Measure`; player report: TOO HU... at a small resolution). A birth spawns the newborn into her squad 2 units along +X
  (`PopulationSystem.SpawnIntoPlayerSquad` with `SpawnOptions(IgnoreCaps: true)`, past `max squad size` / `max faction size` as the original;
  rings 12-45 round her when that point is not walkable), takes the cost from her hunger, knocks her
  out for 10 s, sets the newborn's hunger to 1.75 and knocks it out for 600 s. *Open editor on birth* (on) opens the character editor on the
  newborn as a recruit's edit (`ModInterface.OpenScreen(ModScreen.CharacterEditor)`, retried until the newborn is in the snapshot).
- **Verified** (original DLL decompiled, and its shipped source): costs 1.30 / 2.30 / 2.30 raw hunger (buttons show x100), refused only when
  hunger is below the cost; templates `12-QueenBirth.mod` (worker), `10-` (soldier), `11-` (prince); queen KO 10 s, newborn KO 600 s, newborn
  hunger 1.75; spawn at queen + (2, 0, 0) into her platoon and faction; the button at window-relative (0.52, 0.9205, 0.22 x 0.0499) with ARRANGE
  (0.22179 wide) set to x 0.7615 for a queen and 0.6615 otherwise (DLL constants at 0x1800114d8-f0); popup 176 x 100 (`Kenshi_FloatingPanelSkin`, the game's own context menu skin, as here), buttons 24 high every
  30 from 8; a queen is a race whose string id contains `Queen` or `57335-Newwworld.mod`, or whose name contains `Queen` (case-sensitive); the button
  reads GIVE BIRTH, or TOO HUNGRY below 1.30; the popup hides after more than 10 frames with the pointer off it; `ShowEditorOnBirth` (default
  1) in `%LOCALAPPDATA%\kenshi\QueenBirth.settings`, set by a tick box on the Mods options tab (here a Mod setting). Its log lines (spawned from
  a template with hunger 1.75 and knocked out for 600 s; no newborn) go to the mod log.
- **Verified** (record dump of the Workshop `QueenBirth.mod` of 2026-08-29, and the port's log): it defines `12-QueenBirth.mod` ("Worker
  Drone", race Hive Worker Drone), `10-` ("Soldier Drone", Hive Soldier Drone) and `11-` ("Hive Prince", race `5346-stick_people.mod`), so all
  three are offered; a kind whose template is missing is left out. The soldier and prince rows are enabled only at hunger 230 or more (of 300).
  Without `QueenBirth.mod` the worker falls back to a CHARACTER named "Hive Worker Drone" (or of that race).
- **Deliberate differences**: the original takes the hunger and knocks the queen out before spawning, so a missing template or failed spawn cost
  her; here nothing is paid unless the newborn appears. Its unpause and speed 1 before the editor opens (to settle its spawn) is not needed.
- **Deliberate**: the popup hides only after the pointer has been off it for more than 10 frames **and** 1/6 s (the original's 10 frames
  at 60 fps); 10 frames alone were 70 ms at 140 fps (player report: the rows were hard to click).
- **Deliberate**: kinds without a template are not offered (the original shows them and charges for nothing). The button and ARRANGE's move
  show only for a living player queen (the original: any queen's inventory window). **Unknown**: whether Meitou's inventory layout has
  ARRANGE at the original's 0.6615 (the move is relative, so the gap to the button is the original's either way).
- **Observed** (2026-11-29, Meitou 0.24.3 nightly, Exiled Queen start, Hive Queen picked in the start's editor): the button shows, the popup
  opens with its three rows, a worker drone and a hive prince were born into her squad knocked out, and the editor opened on the newborn.
- The Exiled Queen's `Da Queen` (`13-QueenBirth.mod`) names no race: the start's editor gives her Hive Queen; started without the editor
  (`--new-game`) she is a Greenlander and gets no button.
- **Verified** (record dumps of the Workshop files): *Exiled Queen* (3702800479) shares no record id with `QueenBirth.mod`, but adds a
  second start also named Exiled Queen, playing race `42-Exiled Queen.mod` "Exile Hive Queen", which the queen rule above
  takes as a queen (not tried in game).
  *Hive Queen* (918787224) edits the same race `57335-Newwworld.mod` (playable, `hunger rate` 2.0, natural armour, special food) and the
  Hive race group; its hunger rate empties her hunger twice as fast, so TOO HUNGRY shows sooner.
- **Start names** (port's, display only, `StartNames` as a shown-text source): the new-game list shows only a start's name, so with both
  mods the two Exiled Queen starts read *Exiled Queen (Birthing)* (`11-test.mod`, when its name contains Queen) and *Exiled Queen
  (Fogmen)* (`31-Exiled Queen.mod`). Not checked in game.

## Missing

- Nothing beyond the deliberate differences above; not checked in game.
