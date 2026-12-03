# Recruit Markers (port)

Port of *Recruit Markers* (Workshop 3820514162, LEOPARD's MCM fork, version 4; it replaces LtEast's Recruitable NPC Highlighter; no licence
stated in the item), from its DLL (`RecruitMarkers.dll`, Ghidra decompile), `RecruitMarkers.defaults.ini` and `README.txt`. Its catalogues
(`locale/*/LC_MESSAGES/recruit_markers.mo`) and marker pictures (`gui/gfx/recruitmarkers_*.png`) are read at run time from the installed
original (a required item). Without it no markers show (no pictures) and the settings are in English.

- **Settings** (**Verified**, decompile of its settings page and ini reads): the original's keys, defaults, ranges and groups (General, Who,
  Look, Diagnostics); labels and hints are its catalogue's msgids. A colour that does not read as `#RRGGBB` falls back to the original's.
- **Show gate** (**Verified**, decompile): markers show while the show key is held, or always with Show key NONE. ALT (default) is the
  game's Highlight key (Alt) or the mod's own "Show key" action (unbound; any key or chord the player binds). Hidden with the interface.
- **Who** (**Verified**, decompile of its scan): living, loaded characters within the distance of the camera's centre. Recruit marker: not a
  player character; animals only with Animals on; unique ones (CHARACTER `unique`) with Unique characters on, others with Ordinary recruits
  on; and the dialogue lets them join. Coin: not a player character, CHARACTER `is trader`. Star: the squad's own leader with another living
  member still in the squad (2 to 1024 listed); player squads only with Include player leaders.
- **Joining** (**Verified**, decompile of its dialogue walk): the player-talks-to-me conversations (event 1) are walked, 40 deep and 4000
  lines at most; a line with effect 3 (join with edit) or 18 (join fast) that passes makes the character recruitable. Locked conversations and
  those whose "is character" list leaves the character out do not pass. Meitou: `DialogueDatabase.SetFor`, the character's `DialogueLocks`.
- **Look** (**Verified**, decompile of its draw step): one row per character, nearest first, centred over the head point plus Height above
  the head (cm, /10 to world units): recruit marker and coin Marker size wide (36/38 as high), star Leader star size square, 4 px apart and 4
  px above the point, bottoms aligned. Tinted with the colours, alpha Opacity / 10; a unique recruit pulses between 0.55 and 1 of it every 1.6
  s. The limit counts markers: a character's recruit marker is drawn even at the limit, coin and star only below it. Back layer.
- **Distance** (**Verified**, decompile): Distance is compared with the distance in world units as it is (150 reaches 15 m), not metres.
- **Timing** (**Verified**, decompile): candidates rescanned every 0.75 s; an answer kept 10 s, stale ones dropped after 60 s. The port
  scans in the tick (`AddSystem`, slow step) and keeps an answer for good per dialogue set while the character has no locks (sets do not
  change), at most 30 new walks a scan (the original's 40 a second).
- **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): coins over a trader and stars over squad leaders in the Hub.

## Missing

- **Only if recruitable right now** (CheckConditions): the game's dialogue condition check (money, relations, imprisonment, for the nearest
  selected character) is not public in Meitou, so the port marks everyone whose dialogue can end with joining, as the setting's Off does.
- Once-only lines already said still pass: the dialogue system's memory of said lines is internal.
- Head point: no bone positions for mods, so the top of the hull (name-tag height less 5) stands in for the `Bip01 Head` bone.
- Detailed log writes to the game's log (`log.txt`), not `RE_Kenshi_log.txt`. No Harmony patches.
