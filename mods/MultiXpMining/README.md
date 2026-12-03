# Multi XP Mining (port)

Port of *Multi XP Mining (QoL)* (Workshop 3829848414, LEOPARD; no licence in its files), from its plugin (`MultiXPMining.dll`, Ghidra
decompile), `MultiXPMining.defaults.ini`, `SourceData/*.ini` and README. A system after the standard ones (`AddSystem`, `SystemAnchor.End`,
serial slow step) grants the extra experience through `XpService.Continuous`; settings through `AddSettings`; `UnknownSources.ini` is written
from an `AddFrame` callback. No Harmony.

The installed original is a required item: its `SourceData` tables and its catalogues (`multi_xp_mining`: en_GB, ru_RU, zh_CN, through
`AddTranslations`) are read from its folder at start. Without it there are no tables (every mine uses the Defaults settings) and the settings
are English. The port's own `SourceData` folder, if made, is read after the original's.

## Facts (Verified: decompile of the plugin's XP hook, delivery step, INI reader and MCM page, unless marked)

- **When**: the plugin hooks `CharStats::xpStat_timeBased`; after the game's own gain, for Labouring, it handles a living player character
  (`isPlayerCharacter`) that works a building. Port: a living `CharacterCold.IsPlayer` character whose `SkillInUse` is Labouring with this
  tick's `SkillInUseTick`, at the machine of its `OperateSite` (machine work sets both, `ProductionSystem.OperatingXp`; **Observed** by
  reading the engine). Training dummies are left out: they train through the capped entry, which the hook never sees.
- **Rule**: the tables' section named by the building's string id; else, for a building whose functionality has `function` BF_MINE (1) or
  BF_MINE_NATURAL (27) and `stat used` Labouring, the `[Defaults]` numbers; else no extra experience (an unknown source). A disabled section
  gives none.
- **Raw ticks**, per stat (Strength, Toughness, Dexterity), each Labouring tick: carry += Extra XP multiplier x the source's multiplier; the
  whole part is that tick's raw ticks, the fraction carried. Nothing, and the fraction dropped, when that product is 0, or with caps on when
  Cap multiplier x the source's cap is 0 or the stat's base level has reached it. A worker's fractions are dropped when it changes source or
  after a 1.5 s gap, and on load, new game and any settings change (the port: a new world gets a new system).
- **Delivery**: each raw tick is one `xpStat_timeBased` call for the stat (the plugin queues them and calls them on the next frame); with caps
  on it stops once the base level reaches the cap and sets a base level past the cap back to it. Port: at once, `XpService.Continuous` with
  the time-based amount of these stats (0.5, as machine work) and source `Work`, so race multipliers, the XP settings and other mods'
  experience filters apply as to the game's own gain.
- **Settings** (`[General]`, defaults ini): Enabled 1, Extra XP multiplier and Cap multiplier 1 (0 to 10, two decimals), Enable skill caps 1,
  Record other work sources 1, Detailed log 0. `[Defaults]`: Strength 0.25 up to 15, Toughness and Dexterity 0 and 0. Changes apply at once.
- **Tables**: `*.ini` in file-name order, `[Metadata]` skipped. A section starts from the rule an earlier file gave the same id, else from
  `[Defaults]`, and changes only the keys it names (`Enabled`, `DisplayName`, `<Stat>Multiplier`, `<Stat>Cap`). A number counts only when the
  whole value is a finite number, held to 0..10 (multipliers) and 0..1000 (caps), the floats in the plugin's data; a switch reads
  true/yes/on/1 and false/no/off/0 (any case). Reload source tables rereads the files.
- **UnknownSources.ini** (port: in its own folder; the plugin's beside its DLL): an unknown source worked with Labouring is written once a
  session (up to 4096) as a section with `Enabled=0`, its name and the `[Defaults]` numbers (`%.6g`), adding only keys the section lacks; on
  the interface's thread, at most 16 a frame, a failed write logged and retried after 5 s. It is never read as a table: copy a section into a
  `SourceData` file to enable it.
- **Detailed log**: a worker summary (name, source, raw ticks, caps, base levels) at most once per worker every 5 s, and one note per source
  that has no rule or is disabled.
- **Base level**: the plugin reads `CharStats::getStat(stat, true)` and its cap hint says "base skill level"; the port reads the stored level.
  **Unknown**: the flag's exact meaning.

## Missing

- **Source editor** (the MCM page's searchable source list with per-source fields, Reset, and edits saved to `SourceData/99_UserOverride.ini`):
  the settings API has no list of rows built at run time. Edit the `SourceData` files (or add the port's own) and press Reload source tables.
  A `99_UserOverride.ini` in the original's folder is read in its file-name place, as the plugin reads it.
- **Catalogue scan** when the settings open (every mine of the merged database): the port finds mines as they are worked.
- **Wall clock**: the plugin's 1.5 s gap is wall-clock time; the port's is game time, so the simulation stays deterministic.
- **Detailed log hint**: the original's names `RE_Kenshi_log.txt`; the port's (mod log) is English only. Its translation diagnostics are not
  ported.
- **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): working a Stone Mine with nothing carried, Strength gained 5.8% of a level while
  Labouring gained 21.3% (about the default multiplier of 0.25).
