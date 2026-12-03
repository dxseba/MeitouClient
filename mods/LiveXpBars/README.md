# Live Xp Bars (port)

Port of *Live Xp Bars (QoL)* (Workshop 3812150449, LEOPARD; no licence in its files), from its plugin (`LiveXpBars.dll`, Ghidra decompile),
`LiveXpBars.defaults.ini` and README. An `AddFrame` callback tracks the shown character's skills; an overlay contribution (`AddUi`,
`UiSlots.Overlay`) draws the bars; settings through `AddSettings`, the setup key through `AddKeyAction`. No Harmony.

The installed original is a required item: its catalogues (`live_xp_bars`: en_GB, ru_RU, zh_CN, through `AddTranslations`) are read from its
folder at start, so the settings and the setup hint show in the game's language. Without it they are English. Skill names are the game's
skills-window labels through the game's catalogues.

## Facts (Verified: decompile of the plugin's frame update, row builder, colour code, ini reader and MCM page, unless marked)

- **Skills**: 33 rows in the skills window's order (attributes, combat, thievery, science, crafting, labour; hive medic, vet, weapons, mass
  combat and survival are not watched), named as that window names them. Port: levels from `CharacterSnapshot.AllSkills` of the frame's shown
  character (`ModFrame.Shown`), the values Meitou's stats window shows; the plugin reads `CharStats::getStat(stat, true)` (**Unknown**: the
  flag's meaning).
- **Growth**: a level above the last one seen by more than 0.00001 marks its row trained at that moment. Another character (or, port, another
  world) starts again from its levels; a frame gap over 2 s retakes the levels without counting a growth.
- **Fade** (wall-clock seconds; port: `ModFrame.Seconds`): a row fades in (1 / Fade in per second) while its last growth is within Hold, or for
  good with Keep trained skills on screen once it grew, else fades out (1 / Fade out per second); a fade of 0.01 s or less is instant. A row
  shows while above 0.004 opacity. Hidden with more than one character selected (Hide when several are selected) and, with Hide with the
  interface, while the interface is hidden.
- **Row** (px): name column NameWidth, level 40, percentage 60, each followed by ColumnGap, then the bar (the game's empty progress-bar skin,
  12 high) to the row's Width; rows 24 high plus RowSpacing, stacked in table order from Left, Top. Level: the whole part; percentage: the
  fraction x 100 with one decimal, at most 99.9 %. The place is held on the screen (left edge at most 80 px from the right).
- **Colours**: level steps `Level0` to `Level90` (each for ten points), `Level100` from 99.5, `Above100` from 100.5; smooth colours blend from
  a step to the next across its ten. The level is coloured by its value, the percentage and a `value` fill by the progress in per cent; with
  colouring off they take Plain. A level colour that is not `#RRGGBB` keeps its default. Background `game` is the game's floating panel,
  `#RRGGBB` a flat fill (port: a tinted white square), as opaque as Background opacity times the most visible row.
- **Setup** (SHIFT+B): the first four rows at full opacity, a hint line and a frame to drag; the place is kept in `Left` and `Top` (the plugin
  writes its ini, the port its settings).
- **Settings**: Enabled 1, Hold 3 s (0 to 30), Fade in 1 s (0 to 10), Fade out 5 s (0 to 30), Keep trained skills on screen 0, Hide when
  several are selected 1, Hide with the interface 1, row spacing 0 (-8 to 40), name column 150 (40 to 300), column gap 8 (-30 to 40), row
  width 460 (240 to 1200), colour the level and the percentage 1, Left 40, Top 260; Colours: smooth 1, Name/Plain/Hint `skin`, bar fill
  `value`, background `none` at 0.6; the twelve level colours of the defaults ini; Detailed log 0.

## Missing

- **Game palette** (`auto`, and `skin` text colours): the plugin reads `kenshi_colours.xml` through MyGUI or leaves the text skin's colour;
  the port uses the plugin's fallbacks (#EBE5D1 for name and plain, #B3B3AD for the hint). Colours from the interface theme (`UseGameTheme`)
  is left out, as the port has only those fallbacks.
- **Bar fill `skin`**: the plugin's untinted white fill; the port draws the game's filled progress-bar skin.
- **Fonts**: the plugin re-applies the text skin's font for interface mods (FontRefresh); the port uses Meitou's standard font.
- **Detailed log**: the line goes to the mod log when it changes; its hint is the port's (English).
- **Unknown**: text alignment within the level and percentage columns (port: right-aligned).
- **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): Athletics while running, Strength and Labouring while working a mine; the default
  level colours (red for low levels) with no background are hard to read on red ground, as the defaults ini sets them.
