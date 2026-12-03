# Kenshi 200 LVL (port)

Port of *LVL 200 Max [1.4.2]* (Kenshi 200 LVL; Workshop 3786090885, The Anton per its `.mod` header; no licence in its files), from its
plugin (`plugin/Kenshi200Lvl.dll`, Ghidra decompile) and its `Kenshi200Lvl_config.ini`. An experience filter (`IExperienceFilter.Adjust`,
docs/modding.md "Experience") replaces the hooked curve; settings through `AddSettings`. No Harmony.

## Facts (Verified: decompile of the plugin's curve hook and config reader, unless marked)

- **Hook**: the plugin finds the core XP curve by a byte pattern and replaces it (MinHook); its detour gets the stat's address, the amount and
  the curve's cap (101, or a training dummy's level) and works out whose stat it is.
- **Curve**: no gain when the stat is at or above Max Level (anyone). Below the fade level (held below 101) the game's curve
  ((cap - stat) / cap)^2. From the fade level, for a character it applies to: no gain at or above the top (Max Level, or the skill's own cap
  when lower), else the factor is g x ((top - stat) / (top - fade))^2, g = ((cap - fade) / cap)^2 the game's factor at the fade level; a
  character it does not apply to gets nothing at or above the cap, else the game's curve. Then stat += factor x amount when 0 < amount <= 20 and
  0 < factor <= 20. Port: the filter answers cap = top and amount x g x (top / (top - fade))^2, which Meitou's curve turns into the same rise.
  With top 101 and cap 101 that is the game's curve, so the per-skill caps of 101 leave those skills vanilla.
- **Config** (`[Parameters]`; shipped ini values): Enabled 1, Max Level 201 (read as at least 101), Fade Level 65 (held to 0..101), Player
  Characters Only 1, Debug Console 0; per-skill `Science`, `Engineer`, `WeaponSmith`, `ArmourSmith`, `BowSmith`, `Robotics`, `Labouring`,
  `Farming`, `Cooking`, `Medic`, `Stealth`, `Thieving`, `Assassin`, `Lockpicking Max Level` 101 (at least 101). The table maps them to CharStats
  offsets that match those stats in docs/game/character-stats.md (Medic `+0x98` is shared by hive medic and vet). The file is reread when it
  changes (once a second); the port's settings apply at once. Disabled, the hook is switched off.
- **Smallest step**: when a positive gain is too small to change the stored float, the hook moves the stat one float step towards Max Level
  (`nextafterf`), so continuous gains never stall high up. Port: the amount is raised to what Meitou's curve needs for one float step, when
  that is at most 20 (the curve's limit); within a hair of the top it is not, and the stat may stop a little short there.
- **Player Characters Only**: the game's `Character::isPlayerCharacter`; Meitou: `CharacterCold.IsPlayer` (the player's faction).
- **Not touched**: first aid and mass combat, which the game adds straight past the curve (docs/game/character-stats.md "Levelling"), never
  reach the hook; the filter leaves them alone too.

## Levels above 100 in Meitou (Observed, by reading the engine)

- Stats are plain floats with no clamp in `CharacterStats`; the stats window shows the floored level and the fraction as the next-level bar
  (`StatsWindow`), so 150.4 reads 150 at 40 %.
- Training dummies stop at their own level (`XpService.Capped` tests the stored stat first), whatever the cap.
- Some formulas cap the skill at 100 (construction speed, the put-down KO factor, the medkit drain); others run on unclamped (machine work
  speed `ProductionSystem.WorkStep`, the toughness KO point in `MedicalState`), so a stat past 100 keeps improving them.
- Meitou's Squad XP / Others' XP rate above 1 is not applied to a stat at or past 101 (`CharacterStats.RatedBy` sees the game's cap of 101
  before the filters), so above 101 those settings only slow training.

## Missing

- **Debug Console**: no console window; the setting writes the settings to the mod log at start and on each change.
- **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): after every stat was set to 100, Athletics rose to 100.013 in about 18 s of game
  time running, the curve's rate at 100 (the game's own curve gives about 1/180 of that); past 101 not seen.
