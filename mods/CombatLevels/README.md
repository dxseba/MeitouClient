# Combat Levels (port)

The host adds 17.5 levels per doubling of average full head and torso HP above 100 to both levels. Health settings change the baseline and rate or disable the bonus. The true level tooltip is optional.

Port of *Combat Level* (Workshop 3845977790, CombatLevel 0.9.15 by PaiN, GPLv3), from its published source (`source/CombatLevel.cpp`,
`cl_math.h`, `cl_defaults.h`), `CombatLevel.ini` and `README.txt`. Its box picture (`gui/fonts/CombatLevel_box.png`) is read at run time from
the installed original (a required item); without it the framed box falls back to the game's label box.

- **Level** (**Verified**, `cl_math.h`): base = 0.25 x (guard + toughness + off-guard / 2), guard and off-guard the higher and lower of melee
  defence and dodge; armed = 0.325 x (melee attack + (best of katanas, sabres, hackers, blunt, heavy, polearms + higher of strength and
  dexterity) / 2); unarmed = 0.325 x (martial arts + (strength + dexterity) / 2); level = base + the higher. Stats below 0 or not a number
  count 0, at most 100000.
- **True and now** (**Verified**, `trueLevel` / `actualLevel`): the true level from the trained stats as stored; the level now from the stats as
  injuries and gear leave them, melee attack and defence through the combat figures scaled by the injured share, dodge the effective dodge
  when lower. Meitou: `CharacterStats.Stored`, `StatGetter.Get`, `CombatSystem.AttackSkill` / `MeleeDefence` / `EffectiveDodge`, read in the
  tick's slow step (`AddSystem`) every 0.2 s.
- **Colours** (**Verified**, `cl_math.h`): yellow at your level (the selected player character's true level, rounded to whole levels of gap);
  below, through #c0ff00 to green at Colour range levels; above, through #ffb000 to red. The selected character itself is yellow.
- **Over heads** (**Verified**, `nearbyPass`): within Radius m (ten world units each) of the selected player character, at most 256, at the
  name-tag point: "Lvl. N" (cut down) or two decimals; your own with "Your characters", the rest with "Everyone else"; the sizes, boxes and
  text shadow as the settings. Ctrl+F10 (`AddKeyAction`) switches "Everyone else", as the original's F10.
- **By the pointer** (**Verified**, `hoverPass`): the name in yellow and "level-N" above and left of the pointer, in a box, optionally bold.
- **Stats line** (**Verified**, `panelLine`): "Combat Lvl." (capitals as the stats are written, or as set), the true level with two decimals,
  the level now in brackets when it differs; tooltip "True Combat Lvl." (`AddCharacterPanelLines`).
- **Box** (**Verified**, `boxShow`, `CombatLevel_box.xml`): the picture in nine pieces (3-pixel corners) or the game's
  `Kenshi_GenericTextBoxFlatSmallSkin`; padding 4 + p and 3 + p / 2 with p = Box padding x text height / 16; Box opacity.
- **Max Combat Lvl. 127** (**Verified**, source): your characters' levels and yours for the colours shown at 127.50 at most.
- **Observed** in game (Meitou 0.26.0, new game, 1280 x 960): "Lvl. N" over the characters, drawn through roofs and overlapping when they stand
  close. In Meitou 0.26.3-nightly.20261204 (same set-up) the stats line shows whole under DODGE ("COMBAT LVL. 1.16"), the panel's scroll
  bar reaching it; 0.26.0 showed it only once scrolled and cut its label to "CO...", hence `gameVersion` 0.26.3.

## Missing

- Rune font and "Rune for the whole game" (`Font`, `GameFont`): mods cannot add a named font, so the game's `Kenshi_StandardFont_Large` is used.
- Levels beside shown name tags (yours above the name, others to its right): mods get no name-tag positions, so every level is centred at the
  name-tag point and may overlap a shown name tag.
- "Attack" before the name (`HoverAttack`): the pointer's kind is not exposed.
- Stats line size and bold (`StatsSize`, `StatsBold`): panel lines have neither; the bracketed level takes the main colour (one value colour).
- Downscaling (`Downscaling`, its margins and true blows) and `ColourAgainst`: they rescale stats inside the game's block, dodge and hit sums.
- Leveling tweaks past 100 (`LimitToughnessKO`, `ToughnessHealthPerLevel`, `LimitAthleticsSwimming`, `LimitMartialArtsCut`,
  `MartialArtsCutLimit`, `BlockSpeedLimit`): not ported. `Debug`: none. No Harmony patches.
- Settings use the port's own labels (the original has no catalogues).

## Shared co-op preview (Meitou 0.46.2)

The server shares trained and effective levels for up to 2,048 active characters per scan. Each client draws its own visible labels. Remote labels leave space for peer names and hit numbers. Use only in trusted co-op because the level packet is shared across seats.
