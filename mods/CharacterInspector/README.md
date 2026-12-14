# Character Inspector (port)

Port of *Character Inspector* (Workshop 3772066554, shutori; no licence in the item) with the feature set of LEOPARD's *Character Inspector - MCM
fork* (Workshop 3829848451, GPL-3.0, from shutori's public source), from the original's public C++ source, a decompile of the fork's
`CharacterInspector.dll`, its `CharacterInspector.defaults.ini` and its catalogues. The fork is a required item: its silhouette pictures
(`gui/silhouette`) and `character_inspector` catalogues (en_GB, ru_RU, zh_CN) are read from it at run time. Without it there is no silhouette and
the texts are English; shutori's original item is used for the pictures if only it is installed.

The marks below are about the original's facts. **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): STATS opens the window over the
inventory; the overview, the silhouette's colours and hover, and a part's view with its armour and Back work.

- **STATS button.** In a character's inventory window, 4 px under LIMBS, same size, caption "STATS". When it would not fit above `lbWeapon1`
  (vanilla layout: it does not), LIMBS is packed under OPEN BAG at the short height (LIMBS's, at most OPEN BAG's and 28 px, at most half the room to
  the next widget, at least 12 px) and STATS goes under it. Pressing it again for the same character closes the window. **Verified** (source); the
  original found the next widget among LIMBS's siblings, the port uses `lbWeapon1` (the vanilla one).
- **Protection model.** Per anatomy part, each worn piece with coverage of it adds cut, blunt and pierce times that coverage (a defence above 1.5
  counts as a percentage, so pierce's flat amount reads as one); totals are the parts' average. Mitigation = the average of the three, each capped
  to 0-100%. **Verified** (source).
- **Silhouette.** Layers head, chest, stomach (torsos by hit weight: most hit = chest; the port first matches a torso named chest or stomach,
  because Meitou lists the stomach first and the rank alone put it on the chest picture, **Observed** in game), arms and legs by side, else by
  name. Each is filled red (<= 33%), orange (<= 66%) or green, grey without a part; the part under the pointer lights (`_hl`), and in part view
  the shown part stays lit. Hover and click use `body_hitmap.png` (red channel 1-7, alpha < 0.05 none). **Verified** (source); pictures stretched
  to the original's relative boxes (window 0.30, 0.20, 0.34 x 0.48 of the screen; body 0.02, 0.04, 0.40 x 0.92 of its client). The port's window
  is at least 640 px wide and drawn over the game's windows (`UiOverlayLayer.Popup`, as the original's MyGUI `Window` layer over the inventory);
  a row's labels whose texts do not fit equal columns get their texts' widths, and a label still too wide is shrunk to 0.7: port choices so small
  screens show whole texts.
- **Overview.** "Mitigation ~N%", "Cut / Blunt / Pierce N%", the fork's "Environment" row (Dust, Acid, Burn, Gas, Rain: worn protection x 100,
  capped at 100%, as the fork's version 2), "Click a body part", then the parts in two columns with "~N%". **Verified** (source, fork strings and
  constants); the environment row's exact spacing is **Observed** only.
- **Part view.** Caption "name - part", its mitigation and resists, "Armour on this part", each piece's name and Cover / C / B / P, or "None -
  unprotected"; Back returns. The gear is read again when a part is opened. **Verified** (source).
- **Settings** (ini keys): Enabled (`Enabled=1`), Inventory button (`InventoryButton=1`), Detailed log (`Debug=0`: logs to the game log).
  **Verified** (defaults ini, fork strings).
- **Engine API only:** inventory screen overrides and controls, an overlay window, a paused command read by an `IPausedCommandHandler` system (so it
  works while paused), `WeatherSystem.Protection` for the environment. No Harmony.

## Missing

- Armour piece icons in part view: the API has no inventory-icon picture for an item, so rows show the name only.
- The window is an overlay in the game's colours, not MyGUI's `Kenshi_WindowCX` frame; its title bar has an X button.
- The Detailed log hint is the port's own English (the fork's names RE_Kenshi_log.txt).
