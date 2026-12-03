# Hidden Faction Relations (port)

Port of *Hidden Faction Relations* (Workshop 3699367182, Emkej, RE_Kenshi plugin; no licence stated in the item), from a decompile of its
`Hidden-Faction-Relations.dll` and its `mod-config.json`. The original is not needed: the port has no data or texts of its own author's lists.

The marks below are about the original's facts. **Observed** in game (Meitou 0.26.0, new game, 1280 x 960, Inside Peeler Machine start):
Ctrl+Alt+G opens the window with 30 hidden factions at -100; the Scope button switches to all (102).

- **Window, not an Options tab.** The original added a "Hidden Factions" tab to the game's Options window and its shortcut opened it there. The API
  has no Options tab, so the same view is an overlay window toggled by the key action "Hidden Factions" (Controls page; default Ctrl+Alt+G, from
  `openMenuKeycode` 34 with `openMenuRequireCtrl`/`openMenuRequireAlt`). Esc or Close shuts it. **Verified** (config and DLL strings).
- **Rows.** Hidden = the faction record's `not real` flag; the scope toggle ("Scope: hidden" default, "Scope: all") shows hidden or all factions,
  the player's own left out (**Unknown** whether the original listed it). Each row: name, origin (record id after the first `-`, else "Unknown
  origin"), value (one decimal when it has a fraction above 0.001, else the whole number) and band (<= -75 HATED, < 0 HOSTILE, 0 NEUTRAL, < 75
  FRIENDLY, else ALLIED). **Verified** (decompile).
- **Filters.** Total M is counted after the scope; then "Non-zero only" (on by default; |relation| > 0.001) and the search: the typed text,
  lower-cased, found in the lower-cased name or else the origin. "Showing N / M hidden factions" (or "factions"). **Verified** (decompile).
- **Sort.** Relation ascending (default), Relation descending, Name A-Z, Name Z-A; one button steps through them (the original: a combo box). Ties
  by name: **Unknown** in the original.
- **Cards and colours.** TOTAL HIDDEN (TOTAL SHOWN for all) = N, HOSTILE / FRIENDLY / NEUTRAL = rows below, above and at 0. Values and counts red
  (0.95, 0.33, 0.28) below 0, green (0.33, 0.86, 0.55) above, yellow (0.90, 0.78, 0.38) at 0; total 0.92 grey, origins 0.48, labels 0.72. "Player
  faction: name [string id]" above. Empty-state texts as the original's. **Verified** (decompile constants and strings).
- **Settings** (`mod-config.json` keys): Enabled (`enabled`, on), Auto-focus search on open (`autoFocusSearchOnOpen`, on), Search width
  (`searchInputWidth`, 270, 120-720), Search height (`searchInputHeight`, 34, 22-48, the toolbar's height), Debug logging (`debugLogging`, off: logs
  each view change with N / M). **Verified** (config file; ranges from the DLL's clamps).
- **Relation.** Meitou's player-to-faction relation (the faction tab's value). The original read the faction's own entry for the player.
  **Observed** (engine: relations are kept per pair).

## Missing

- Word jumps in the search box (Ctrl+Left/Right/Delete): the API's text box has none, and key input does not reach a mod while a text box has the
  keys.
- The original left out factions with no relation entry for the player; Meitou keeps every pair, so they show at their value (0 is hidden by the
  default non-zero filter).
- `debugSearchLogging` and `debugBindingLogging` (the original's search and key-binding traces) are folded into Debug logging; the shortcut's key
  and modifiers are the key action's binding, not settings.
