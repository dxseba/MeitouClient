# Elemental Enchantment (port)

Observed with the Citadel Workshop release on Meitou 0.59.2. The 144-row boss table contains 143 usable entries. Row 32 resolves to a faction campaign and is skipped. The earlier table reader remains available for older originals.

Port of *Elemental Enchantment* (workshop 3832978749), rebuilt from its description and its decompiled plugin (`ElementalEnchantmentTest.dll`).
The original's data (`Elemental Enchantment.mod`: Elemental Haven's town, raids, bosses, wards, cores, recalibrators, vendors, workbench) and
particles load when that mod is enabled beside this one.

- **Model**: every character has one elemental level (experience 0 to 47600; level L needs (4 L + 76) L, so 80 for 1 and 47600 for 100), a
  main element and from level 50 a secondary one, chosen in its **ENCHANTMENT** panel (see Window). Choosing None as the main element, or
  the secondary's element, clears the secondary; the secondary needs a main element, and None clears it. The main element weighs 1; a
  secondary unlike it 0.25 at 50, then 0.35 / 0.45 / 0.55 / 0.65 by decade and 0.75 at 100. The stats window's *Elemental Enchantment* skill
  (this port's) shows the level and the way to the next. When something else sets that line (the debug menu's Edit characters window),
  the port takes its value as the level within 15 ticks. The debug menu's "every stat 100" leaves code-mod skills alone, so it does not
  change the level. Kept by lasting id in the sidecar (version 2; a version 1 save's active element becomes the main one), and each player
  character's also on its STATS record in the save (`World.SaveFields`: `ee profile` = 1, `ee xp`, `ee carry`, `ee main`, `ee second`,
  `ee favoured`, `ee flags`), which an import keeps when it drops the sidecar and the lasting ids: a character met without a profile takes
  its record's before any roll (**Verified**: a new game's character saved, then imported, kept its experience and favoured element). A save
  made before these fields must be loaded and saved once before it is imported. The original keeps its state in the save as well
  (**Observed**, decompile FUN_18000f880 / FUN_18000f8f0: a `SB_Affinity` block with one `SB_Data` entry of three 32-bit values).
- **Window** (**Verified**, decompile of the current plugin: FUN_180010ea0 layout, FUN_1800120a0 texts, FUN_180012a80 effect lines,
  FUN_1800134c0 radar, FUN_1800148f0 figure; **Observed**, a Workshop screenshot of the original in Japanese):
  - The ENCHANTMENT button sits inside the stats window under the attributes, at (15, 260), 170 by 26 (shrunk in a stats window under 460
    by 380, to 65 % at most). It shows for every player character and toggles the panel. The panel starts open, and its open state is
    shared by all characters and not saved.
  - The panel (no MyGUI window; skins `Kenshi_GenericWindowHeaderSkin`, `Kenshi_GenericWindowSkin`, `Kenshi_GenericTextBoxSkin`,
    `Kenshi_Button1Skin`, the progress bar skins; font `Kenshi_PaintedTextFont_Medium`) is 530 by 494, 12 pixels right of the stats window
    and 10 down, times *Enchantment panel scale*. Dragging its header moves it.
  - Contents: the next three unlocks ("TRAIL LV20 > HIT GLOW LV40 > DUAL LV50", then SUB with its share per decade; ELEMENTAL MASTER at
    100), "ELEMENTAL <level>" and the bar to the next level, the figure, the ward's element name, the aptitude pentagon with each vertex's
    percentage, the resonance status, the MAIN and SUB tabs ("SUB 75%" from level 50) with a row of Fire, Lightning, Wind, Water, Ice and
    None each, the summary ("MAIN Fire SUB Wind", Locked below 50), two effect lines, the resonance hint and up to three resonance bonus
    lines.
  - Effect lines show the slot the tabs view: MAIN counts the secondary at its share; SUB counts the secondary alone, times its share.
    Strength = *Effect strength* (tenths, capped at 5). Fire blunt k1; Lightning armour penetration k1 and attack / bolt speed
    (Wind k2 + Lightning k3); Wind attack / block speed k2; Water cutting (Ice k2 + Water k1); Ice bleed k4 and cutting as Water's.
    Here k1..k4 are the Bonuses and Speed coefficients at the level.
  - Pictures, each a 256 by 256 canvas:
    - Figure: the original's `plugin/ee_silhouette.bgra` (1199 by 1312 BGRA, no header; its opaque box x 222 to 1073, y 11 to 1295, drawn
      at 150 by 228). Coloured dots at the head (main) and chest (secondary) lead lines to an end dot, which is the average of the set
      slots' colours (grey with fewer than two). A worn ward adds a lamp at the belt with its own line.
    - Pentagon: radius 97, clockwise from the top Fire, Wind, Ice, Water, Lightning. The aptitudes are filled green over a brown ground,
      with four grid rings and a dot per vertex (blue on the main element). Each vertex carries its icon from `plugin/ee_elements.bgra`
      (2172 by 724, five 434-wide cells: Fire, Lightning, Wind, Water, Ice).
  - Element colours: None #828282, Fire #C65F37, Lightning #6894BF, Wind #69A071, Water #4E97AC, Ice #97BCBF.
  - Port: the pictures are drawn into PNG files in `%LOCALAPPDATA%\Meitou\mod-cache\<mod id>` (one per look), read from the installed
    original. Without them, the figure is a plain grey stand-in and the pentagon has no icons.
- **Bonuses** (`ICombatHitFilter`, melee and bolts), base = cut + blunt of the blow (at least 0), m = *Effect strength* (cap 5), w = weight:
  Fire blunt + m w (0.05 + 0.001 L) base; Water cut + m w (0.05 + 0.001 L) base; Ice cut + m w (0.02 + 0.0008 L) base and bleed multiplier
  + m w (0.1 + 0.004 L); Lightning armour penetration + m w (0.05 + 0.001 L).
- **Speed** (`ICombatSpeedFilter`): attack rate x (1 + m (w_Wind (0.02 + 0.0008 L) + w_Lightning (0.01 + 0.0004 L))); block rate x (1 + m
  w_Wind (0.02 + 0.0008 L)); rates above 100 untouched. Crossbow reload (`Reload`) x (1 + m w_Wind (0.02 + 0.0008 L) + 0.02 r with a Wind
  resonance) and bolt speed (`Projectile`) x the attack factor without resonance, each only when that factor is between 1 and 2 (a bolt
  only below 10000 units/s).
- **Experience**: each landed hit (melee or bolt, not an execution) with a main element gives 4 x *Elemental XP multiplier* (in tenths, at
  most 20x) x the main element's aptitude %, hundredths carried. **Aptitude**: 60% each, the favoured element 100% and its two neighbours on
  the ring Fire, Wind, Ice, Water, Lightning 80%; 1 in 100 characters 100% in all (rolled from the lasting id); *All elemental aptitudes 100%*
  flattens it. *Recruit ability chance* (100%) decides whether a new character has elemental ability at all.
- **Where the record lists come from** (the port ships none): the bosses, the wards and the recalibrator are read at start from the installed
  original's plugin (`plugin/ElementalEnchantmentTest.dll` in Workshop folder 3832978749 beside this mod, else in the code-less mod named
  "Elemental Enchantment"), read as bytes and never loaded (`PluginTables`, `PeImage`). A valid `bosses.json` / `items.json` in this mod's
  folder overrides the plugin's bosses / wards and recalibrator. Each part the plugin does not yield (not installed, or a shape or value that
  does not match) is none, logged once.
  - Plugin layout (**Observed**, Ghidra decompile and the bytes of the Workshop build): the bosses are a static array of 24-byte rows in
    `.rdata` (id pointer, main, secondary, level, padding; elements in the port's `Element` numbering), indexed by a small accessor that
    bounds-checks against the count; the wards are not data but one check function (id length, a shared tail string, a first character
    mapped to an element); the recalibrator is a literal compared in the item-use handler. The reader finds each by its instruction pattern
    in `.text` (exactly one match required), follows the RIP-relative address, and checks every id (`<n>-<file>.mod/.base`, the length the
    code checks, the record type where the loaded data has the id: a boss row naming another type is left out, a ward or the recalibrator naming
    a non-ITEM rejects that part), element range, distinct main/secondary and ward elements, level 1..100.
  - Reader **Observed**: a scratch program run against the installed DLL returned 70 bosses, 5 wards and the recalibrator, identical (hash)
    to an independent byte-level extraction; a copy with one corrupted level was rejected. `mod-check` on autosave0 (base game plus the enabled mods): one boss row
    names a FACTION_CAMPAIGN there and is left out; the wards and the recalibrator pass.
- **Bosses**: the listed CHARACTER records fight with a fixed main, secondary and level. Override format, record id to
  `[main, secondary or "None", level]`:
  `{ "1234-example.mod": ["Fire", "Lightning", 80],`
  `  "5678-example.mod": ["Ice", "None", 45] }`
- **Wards and recalibrator** override format (`items.json`):
  `{ "wards": { "11-example.mod": "Fire", "12-example.mod": "Ice" }, "recalibrator": "13-example.mod" }`.
  A listed ward worn in the belt slot takes *Device damage reduction* (10%, 0 to 30) off incoming cut, blunt and pierce (none at effect
  strength 0). Main, secondary and ward all different is a **resonance**: per element in it, at r = *Resonance strength* x effect strength
  (cap 5), Fire +2% of the base as blunt, Lightning +0.02 armour penetration, Water +2% as cut, Ice +0.05 bleed, Wind +2% of the play rate.
  The recalibrator's right click in the bearer's own inventory (not a bag, never in trade) uses one up and rerolls the aptitude
  (`AddItemUse`): an ordinary character becomes rare 1 time in 100, else favours one of the four other elements; a rare one becomes ordinary
  with any of the five favoured; one without ability gains it with a fresh aptitude (one of five, rare 1 in 100), its main element the
  favoured one (any of five when rare), no secondary, its experience kept. The original seeds the roll from the clock; the port from the
  lasting id and the tick (deterministic).
- **Verified** (decompiled DLL): the ward is the item of the belt section (`getSectionOfType` with AttachSlot 14, `mov edx, 0xe` before the
  call); the reroll rule above (its 1-in-100 and pick-one-of-four branches, the element order Fire, Lightning, Wind, Water, Ice and the
  ring table 0, 2, 4, 3, 1); a bolt carries the main element's and, when set, the secondary's bolt system, behind a switch that is 1 in
  `.data` and never written (no setting, no level of its own).
- **Looks**: while a character has a main element its held blade gives off the original's blade system (`SB_Prototype_Fire`,
  `SB_Prototype_<Element>Blade`) and, once the secondary counts, the secondary's too (`KeepEffect` on `EffectAnchor.Weapon`); unarmed, both
  hands (`Bip01 R/L Hand`) give off `SB_Prototype_HandFire` / `SB_Prototype_<Element>Hand`, sized 0.8 / 0.9 / 1 / 1.1 / 1.15 (below level 20,
  40, 80, 100; at 100). The blade systems are sized by the level too
  (`EffectAnchor.Weapon(...).Sized`), and every size is 1.3x for 0.18 s after the character lands a hit (renewed in place). A bolt an
  enchanted character shoots carries its main element's `EE_Bolt_<Element>` (Fire `SB_Prototype_HandFire`), and the secondary's once it
  counts, until it lands
  (`AddProjectileFeed`, `EffectAnchor.Projectile`). From level 20, with *Weapon trails*, an armed character leaves a trail while it swings
  (`CharacterSnapshot.Attacking`): a camera-facing ribbon from one point on its blade (`KeepTrail` on `EffectAnchor.Weapon(id, offset)`,
  material `EE_Trail`, the original's element colour at alpha 0.28 fading out over 0.47 s). From level 40, with *Impact effects*, hits burst the main's and the secondary's `EE_Impact_<Element>` on the victim for
  1 s; a ward's wearer shows `EE_AuraPreview` (Fire) / `EE_DeviceStorm` (Lightning) / `EE_Device<Element>` at its pelvis on its hits
  (*Device combat effects*). Without the original's particles, base-game stand-ins in the element's colour (`kenshi_fire1_small`,
  `kenshi_sparks`, `kenshi_smoke3_small`, `kenshi_light_dust_particles1`; impacts `small- fire2_torch`, `small- sparks1`,
  `small- smoke3_small`, `Dustkick01`, `Footsplashes01`; **Verified** base-game with `meitou-tools record` and `particles effects`).
  *Blade tint* (off; this port's own) also tints the blade.
- **Second blade** (**Verified**, decompile FUN_180001490, the original's hook on attaching a mesh to a bone): it tracks every mesh attached
  to `Bip01 Prop1` or `Bip01 Prop2`, and to `Bip01 L Hand` when the mesh's name has `_bare`, `katana`, `sword`, `sabre` or `blade` (where
  Nitoryu hangs its second blade), never one whose name has `sheath`, `crossbow`, `arcane_focus` or `holster`, and gives each tracked blade
  the blade systems and the trail. Port: a second blade drawn held (`EffectAnchor.OnBlade(1)`; the Nitoryu port's) gets the same systems and
  trail, and *Blade tint* tints every held blade. **Observed** (sandbox fight with both ports, a Fire / Lightning fighter at level 100):
  the systems kept on both blades at separate points, fire visible on the blades.
- **Verified** (decompiled DLL and the constants read from it): every formula and number above, the visual table (hand, blade, impact and bolt systems per element; Fire's bolt is `SB_Prototype_HandFire`), the settings' keys and
  defaults (`ExperienceMultiplier` 1, in tenths up to 20; `EffectMultiplier` 1 up to 5; `ShowWeaponTrails` and `ShowImpactEffects` on;
  `AllAptitudes100` off; `RecruitAbilityStep` 10 = 100%; `ResonanceMultiplier` 1; `DeviceDefensePercent` 10 up to 30; `ShowDeviceEffects` on;
  `UIScale` 1).
- **Verified** (decompiled DLL): the reload and bolt factors and their 1..2 window; the trail's material, colours, alpha 0.28 and fade 0.59 a
  second, level 20 and "while attacking".
- **Trail point** (**Verified**, decompile FUN_18000c350): the ribbon's one node sits along the weapon's +Y at (L s + 0.98 L) / 2 - 5 from
  its origin, L the weapon's length, s 0.45 for a mesh whose name has `polearm` or `spear`, else 0.12 (the attach hook's flag, FUN_180001490;
  the blade node of FUN_18000c8b0 uses the same point; constants read from the DLL). Port: (0.12 + 0.98) / 2 of the weapon for every weapon
  (8.5 units = its length, so about 4.7); **Unknown**: the - 5 (needs the length in world units) and the ribbon's width (the engine's
  default 2).
- **Translations** (read at start from the installed original; nothing shipped):
  - The plugin's interface texts (**Observed**, the bytes of the Workshop build and the decompile's lookups FUN_180010720/FUN_180010740):
    tables of rows, one row a language (a pointer to its locale code, then one pointer per text, English first; en_GB, ja_JP, ko_KR,
    zh_CN, es_ES, pt_BR, de_DE, ru_RU, fr_FR). The reader (`PluginTexts`) finds every pointer to `en_GB` in the data sections, takes the
    row width from the next locale-code pointer and accepts a table only with distinct locale codes and valid UTF-8 texts. A scratch
    program against the installed DLL found three tables (window texts, two settings groups: 54 texts in Russian, Chinese and German).
    The game language's texts are added in memory at each start (`AddTranslations(language, messages)`; nothing is written), so the window, the menu row, the panel line and the settings whose English is the plugin's show in that
    language. The port's window uses the plugin's English words (MAIN, SUB, effect labels) so they match.
  - The localisation patch (**Verified**, decompile of `ElementalLocalizationPatchTest.dll`): after the game loads
    `Elemental Enchantment.mod` it loads `plugin/raid-language/<game locale>.eepatch` (an FCS data file, v16; **Observed** read by
    `FcsReader`: 69 records each in 8 languages, 31 in en_GB) as one more data file. Port: the data phase (`IModDataPhase`) applies that
    file's records after the loaded data when `Elemental Enchantment.mod` is loaded (the original right after it).
- **Differences**:
  - The panel moves left as far as it must to stay on the screen: Meitou centres the stats window, so the original's place would run off a
    16:9 screen.
  - The "Enchantment" row of your character's menu and the ENCHANTMENT line of the HUD's character panel (this port's) open the panel on
    its own, centred, unless the stats window shows it for that character.
  - The panel scale does not multiply by the game's own interface factor: the original reads two floats of KenshiLib's `gui`, whose
    meaning is **Unknown**.
  - A chosen button shows the skin's checked text colour; the original sets MyGUI's selected state.
  - The three plugin texts kept in a table without locale codes (the recruit chance setting, its hint, "No elemental ability") stay
    English: that table's language order lives only in its lookup code.
- **Unknown**: whether the bolt's secondary system needs the secondary to count (level 50, as the port takes it) or only to be set;
  everything in play (window, bonuses, bosses, wards, effects) until tested in game.
