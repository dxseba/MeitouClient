# Nitoryu: Dual Wielding (port)

Port of *Nitoryu: Dual Wielding* (enths0, workshop 3812165089, GPL-3.0), from its plugin (`Nitoryu.dll`, Ghidra decompile), its data
(`Nitoryu.mod`), `Nitoryu.ini`, `FCS.md` and `README.md`. The original is a required item: enabled, its `.mod` (38 moves as COMBAT_TECHNIQUE
records, 139 `nitoryu ...` settings on GLOBAL CONSTANTS, the Pair Training Dummies, the NPC lists) loads as data; the port reads its
`Nitoryu.ini`, `lang` files, pictures and two animation skeletons from the install at start.

- **Settings**: all 139 `nitoryu ...` GLOBAL CONSTANTS fields and the ini-only keys of the original (`SettingsTable.cs`, from its
  `FCS-settings.md`): the shipped default, the data's field, then an uncommented `Nitoryu.ini` key; a value out of range is clamped and
  logged once.
- **Pairs**: a fighter with two weapons on the back, or one on the back and one on the hip, both allowed (`nitoryu weapon categories`, katanas and sabres as
  shipped; WEAPON `nitoryu dual wield`; the two vendor lists; `[Weapons] allow / refuse`; never heavy weapons, polearms or bows) and the second
  with a `bare sword` mesh, both arms working, draws both: the one in hand is the main blade, the other the second blade. RACE `nitoryu rig`
  1: the fixed grip, no left-hand fighting; 2: no Nitoryu for the race.
- **Dual Wielding** (`AddSkill`, id `nitoryu.ambidexterity`): seeded the first time a character is seen at `ambidexterity seed` (0.25) of its
  best katana or sabre skill, or the original's saved `NIT_ambidexterity`; a record's or faction's `nitoryu dual wielding` (or the NPC squads)
  starts it there and raises a saved level below it. In a fight it counts x the armour factor (each worn piece's ARMOUR `nitoryu dual
  wielding cut`, else heavy 7 %, medium 4 %; floor 0.3) x the overload factor (o = 1 / (0.95 e + 0.05) - 1 from the encumbrance factor e;
  1 - 5.5 o up to 0.05, then 0.75 - 0.5 o; floor 0.2).
- **Experience**: per melee outcome of a fighter in the dual stance or left-handed: deed x Global damage multiplier x `exp gain multiplier`
  x 0.1 x the base (hit 1, blocked 0.4, missed 0.1, blocked it 0.1, hit taken 2) x the skill-difference factor (Dual Wielding against the
  other's melee defence, its attack when defending) x the race's factor (hit taken: `xp hit taken` x its melee defence factor) x `xp rate`
  x 0.5 x both weapons' `nitoryu dual wielding xp` x the pull (`xp pull`: 1 + (lower weapon skill - Dual Wielding) / 50, 0.25 to 2). Deeds: a
  second-blade parry x2, a landed twin or special x1.5, a riposte's impacts x1.5 (the larger of the two), two attackers within 5 s x1.5 on
  top. The game's weapon XP of an off-hand blow or a second-blade parry goes to the second weapon's skill when the two are of different kinds.
- **Path and ranks**: Path = 60 % Dual Wielding (in the fight) + 10 % each of the lower weapon skill, Dexterity, melee attack and melee
  defence, each input capped at 100; Deshi 20, Bushi 40, Ronin 60 (Dual Wielding 40), Kenshi 75 (60), Kensei 90 (80). A record's or faction's
  `nitoryu path` is a floor that holds its rank past the NPC cap.
- **Moves** (the attack choice, the original's order): specials (rank 3+, Dual Wielding 50 in the fight) on a trigger: a staggered target,
  full pressure, the Cross riposte (25 % within 1.5 s of a block or parry), or the Cross armed in the last 2 s. An enemy more than `far pick
  gap` (35) beyond reach gets the game's pick (the fighter walks in). Then a finisher on a trigger; an opener of the registry (by `chance`;
  one waits for a better ready one; Dash slash 6 to 35 beyond reach, Spin 6 to 25 from rank 4) on its cooldown and roll; the second blade's
  turn: a pending riposte of a main-blade block (rank 3+, 1.5 s, 30 % to 60 %), a Mugen chain, a turn carried from the last attack (3 s), else
  the off-hand share (20 % at Path 20 to 55 % at 100), twins at the twin share (x1.3 equal blades) off the 5 s double-hit cooldown (Kensei
  3.5 to 2 s); a right-arm strike at `main move share` (60 %); else the game's pick. Pool draws are the game's chooser on the moves' category
  21 at Path (capped below a rank held back), 32 calls a pick; `even picks` takes the least played (by `weight`, `weight high`, base strikes
  x0.5 from rank 3; counts shared by every fighter); `no repeat`, `move weapons`, `needs clip` and the `[Animations]` switches filter. Every
  pick but a finisher then passes the final filter: `only my strikes` redraws any other (16 draws; none: the fighter walks in), another mod's
  long move takes the Dash's cooldown (`long dash shared cooldown`) or a special fighter's double hit (`mirror long dash`), a long two-handed
  one is picked again.
- **The blow's weapon**: an impact with `limb 0` (left arm) does the second weapon's own damage, bleeding, penetration and race multipliers,
  times the off-hand damage curve (x1.04 at Path 20 to x1.30 from 70) and the WEAPON's `nitoryu off hand damage`. Every dual blow's cut counts
  Dexterity +12 % (+12 % more in flow) in the game's cut formula.
- **The second weapon's bonus**: half (`off weapon bonus share`) of its attack mod (and its indoors mod inside) and of its defence mod; a
  positive defence mod of a pair of two kinds counts whole (`pair mixed defence share`).
- **Second-blade parry** (rank 2+): a blow the game's pick does not meet may be parried (20 % at Path 40 to 55 % at 100, x1.3 long + short), from
  the front and flanks (110 degrees), from behind at half from rank 3; the faced enemy's blows at half from rank 3, a combo's later blows at half;
  once a game second.
- **Speed**: the game's attack and block rates with Dexterity x1.12 in its formula and the pair's weight (both weapons x 1.25) in its
  weapon-weight rule, then x0.85 at Path 0 rising to 1 at 30, or from there 1 + 0.3 x the shares of Dexterity and Path above 30; in flow
  x1.04; a raised rate stops at 1.5 for attacks (1.8 in flow) and 4 for blocks. An NPC needs strength half the pair's weight (x1.25).
- **Flow** (rank 4+): the `flow attacks`th attack (3, 1 to 8) at the fighter within 5 s gives 4 s of +12 % more Dexterity in the cut, speed
  x1.04 and the cap 1.8; 5 s before it counts again.
- **Learning is hard**: -10 melee attack and defence at Path 0, gone at 40; the split guard's -4 / -4 / -2 defence at ranks 0 to 2.
- **Pressure** (rank 3+): every hit of a dual fighter an enemy blocks piles a stack on it (up to 5, one fades every 3 s, cleared when it lands a
  hit on that fighter); each stack counts `pressure points` (1) in the initiative roll between the two.
- **The same body part** (rank 3+): the second impact of a twin strike on the same enemy within 1 s goes for the part the first hit (80 % at
  Path 60, always from 75).
- **Two enemies, two blades** (rank 4+): the second blade's impact of a twin or the X cut lands on an enemy who attacked the fighter in the
  last 8 s and stands in front (180 degrees) within 2.5 x the second blade's half length, while the main blade stays on the target.
- **Mugen's chain** (rank 5): a landed twin may pull the next twin within 2.5 s whatever the cooldown (25 % at Path 90, 50 % at 100).
- **Left-hand fighting**: with the right arm crippled or gone, the left working and Dual Wielding 50+, a fighter keeps an allowed blade (one is
  used): 70 % damage, 85 % attack and block speed, -10 defence at 50, fading to nothing at 100; the whole body plays mirrored, the crippled
  arm swinging (`limp_arm_swing`).
- **Pair Training Dummies** (BUILDING `nitoryu pair dummy`): instead of the building's stat, a character carrying a pair (sheathed is enough)
  trains Dual Wielding by the game's training rule (with the race's factor) up to the dummy's `output rate` (10 / 20 / 30); without a pair
  nothing trains. The data phase gives them and their researches the `dummy.*` texts.
- **The pose engine** (`[OffHand] mirror_pose`): each frame the left arm takes the right arm's pose mirrored through the body's plane (through
  the upper arms' midpoint, per-bone corrections from the bind pose), after `square_torso` (the chest squared, 0.8) and `uncross` (the right
  hand kept out of the midline, 0.7). Its mode follows the fighter: guard (mirrored, the guard kept), a second-blade strike (`swap_strikes`:
  the right blade keeps its guard), a twin (both swing), a main-hand move or a block (the left keeps its guard), left-handed (the whole body
  mirrored). Blends of 80 ms (0.35 s around attacks), smoothstepped. The second blade sits on `Bip01 Prop1`, the main blade's mirror image;
  without the engine it hangs on `[OffHand] bone` (`Bip01 L Hand`, pos 0.01 0 -0.275) with the fixed grip, and none of the original's clips
  play.
- **Animations** (the original's 69 tracks, laid over the game's and following their timing): a move's `nitoryu clip` over its track at its
  progress (`nitoryu arms` choosing the mode); blocks by the blow's cut direction (overhead, angled left / right with `angled_block_swap`, the
  one-blade main block, scissor X) within `dual_block_cone` (30 degrees) of the facing, their impacts; the back guards (high / low, second or
  main blade, held while the block lasts with `back_guard_hold`); the second blade's parry clip and `parry_pose`; the hit taken on a landed
  blow; the dual draw (back or hip; `dual_draw_hold` hands the blades over mid-draw); the sheathe, or the blood flick instead after a fight
  whose foe is dead, down or out within 8 s (`sheathe_yields_to_jobs`: neither during a hands job); the run and jog holds (from speed 30, 25
  once jogging; `run_stances`, each fighter its own by a hash; `run_hold_free_weight`); the rank's idle stance; `lean_carry`,
  `yield_to_reactions`. "Own animations" off: none of them.
- **Foreign control** (`[Compat] foreign_control` off / auto / on; auto while an assembly named in `plugins` is loaded, ShoulderCombat as
  shipped): a player character's swing that the attack choice did not start marks it driven by that mod for 6 s; its draw, sheathe and
  clips give way and its run hold waits 0.3 s of steady running.
- **Texts**: the original's `lang/en.ini`, then `lang/<code>.ini` (`[General] language`, `auto` the game's), read from the install; a
  non-empty `Nitoryu.ini` `[Stats]` key named as a `stats.*` text without the prefix (`label=`, `rank3_opens=`) replaces it.
- **Meitou stats** shows Nitoryu Path in the same column as Dual Wielding. Without a supported weapon pair it reads zero.
- **Stats window** (`[Stats] show`, `group` 1 the end of Weapons, 2 the end of Combat's first block): the line's value is the stored level,
  with the fight's lower value in red (`62 (-3)`). Hovered, its left panel lists what it affects and trains, in a fight now, overload
  (`13%: x0.68`), armour, the Path with the rank (`Ronin (62)`, what Dual Wielding holds the next rank back), the dual speed, the fight's
  Dexterity, the pair, the five ranks with what each needs and opens (`[Stats] rank_colours`: item grade colours, greyed until reached); the
  right panel the next-level bar, the description, the Path's formula and note, the marks. `rank_in_title`: the rank right of the caption.
  `panel_pair_bonus=0`: the character panel's Attack and Defense leave the pair's part out (the fight keeps it).
- **Rank-up** (`[Stats] rank_up_message`): a player character fighting dual at a rank above the highest kept for it (a save field; the first
  sighting is silent) says "Ronin.", then the messages `stats.rank_up` and `stats.rank_up_opens`.
- **Speech** (`[General] env=stage` only; `prod` as shipped shows none): two blades on a player's draw (20 s), the stance and any-weapon
  toggles, the pressured enemy at the shout stacks (`[Pressure] shout`, 15 s), flow, Mugen (3 s), the split (3 s); one cooldown per character.
- **Marks** (`[Marks] marks`: 0 none, 1 selected, 2 the player's, 3 everyone; `place` 2 heads, 1 portraits, 3 both): the original's pictures,
  flow with its bar, a Mugen chain waiting, pressure pips over an enemy (full picture at the maximum); on a portrait the most stacks the
  character holds on one enemy. `size`, `height`, `tips` (the game's tooltip).
- **Inventory buttons** on the back weapon's cell, player characters only (`[UI] toggle_button=0` hides both, `button_size` 12 to 64, the
  original's pictures, `button_tips`): the dual stance (shown with a pair or while off) and the any-weapon pair (`any_weapon_button`; shown
  with a blunt or hacker pair or while on); both saved.
- **Add-on API** (`INitoryuApi`, the original's `NitoryuApi.h` as a C# interface): an add-on declares the dependency `dxseba.nitoryu` and gets
  it with `Dependency<INitoryuApi>`: is the character dual, its rank, Path and Dual Wielding; events (second-blade hit, parry, special, rank
  change) raised serially; pair rules (the only way a heavy weapon or polearm pairs). `[Compat] addons=0` turns them off.
- **Toggle dual stance** (`AddKeyAction`, default `[UI] hotkey`, none as shipped): the first selected character fights with one blade, or
  with two again; saved with the character.
- **NPCs**: `[NPC] dual` all / authored / off; an NPC fights dual with Dexterity 30, both weapon skills 30 and strength half the pair's weight,
  at most rank 3, or always when opted in (CHARACTER / FACTION `nitoryu dual wielder`, the opt-in squads, `[NPC] opt_in`), with the level and
  Path floor the squads, fields and ini give.
- **Settings page** (Mods page): the port's dual wielding, parry, flow and own-animation switches, then every row of the original's two Mod
  Config Menu pages (92: one per `run_stances` bit), with its `mcm.*` labels, hints, choices and headers in the player's language. Each starts
  at the data's and the ini's value; a value the player sets wins as an uncommented `Nitoryu.ini` key, from the next tick.

## Facts (Verified: decompile of `Nitoryu.dll` and the bytes of the Workshop build, unless marked)

- The pair (`FUN_18002b820`, `FUN_18002b920`, `FUN_18002b390`, `FUN_180026ef0`): up to two weapons from the `back` section and one from
  `hip`; the first back weapon and, when the back holds two, the second back weapon, else the hip one. Two on the back win over the hip one.
  **Verified** for the port with a scratch run of its `Pairs` on the base game's katanas (back + hip, two on the back, two on the back + hip,
  one alone).
- The moves are the `.mod`'s COMBAT_TECHNIQUE records with `nitoryu move` 1 (strike), 2 (twin), 3 (finisher), 4 (opener), all weapon flags off
  and `animal` ATTACK_NULL (21), so the game never picks them; the X cut (`nitoryu clip` x_cut) is the plugin's built-in finisher. The
  specials' registry holds at most 12, by `chance` descending, ties by `max gap`. Built-in defaults: the Cross 3000 ms, roll 0.6; the Dash
  slash 12000 ms, roll 0.85, gap 6 to 35; the Spin 20000 ms, gap 6 to 25, rank 4; `[Moves] *_cooldown_ms` and `spin_min_skill` -1 = the
  record's.
- The tracks live in `character/meshes/{male,female}_skeleton/Nitoryu_L3_{male,female}.skeleton` (69 `nitoryu ...` animations; `ClipTable.cs`
  their switches, full-body flags and timing bases); the DLL loads them itself, and no race links its ANIMATION_FILE `28-Nitoryu.mod`.
- Settings: one table of 139 rows (enum, type, default, FCS field, ini section and key); order default < data < ini; a value outside its
  range is clamped and logged once (`setting_clamped`).
- Pressure (the `CombatClassAI::whoAttacksYouOrMe` hook): the pressure points between the two fighters are added to the game's score.
- Experience: the `Character::hitByMeleeAttack` hook turns each outcome into the five events above; the `xpMelee` hook moves the game's
  weapon XP of off-hand blows and second-blade parries to the second skill only when the weapon categories differ.
- Pose engine: a hook on `Ogre::Skeleton::_updateTransforms` rewrites bone-local orientations after the game's blend. The rig needs `Bip01
  Prop1`, `Prop2` and both clavicles, upper arms and hands, and refuses a skeleton whose bind is asymmetric by more than 0.1 x the shoulder
  span. **Verified** (scratch check with `OgreSkeletonReader`): on both vanilla skeletons the rig builds and the bind pose mirrored from the
  partners is the bind pose (rotations dot 1.000000, positions within 0.033).
- **Observed** (`fcs.def`): the skill is the STATS key `NIT_ambidexterity` in the original's saves.
- The interface: every speech line goes through one helper gated on `[General] env=stage` (en.ini calls only flow, Mugen and split test-only),
  one time per character, cooldowns 20 s (the draw), 15 s (pressured), 3 s (Mugen, split), 0 (toggles, flow); the pressured line fires when
  a block brings the stacks to exactly min(`nitoryu pressure shout stacks`, the maximum). The rank-up keeps the highest rank per character
  (first sighting silent), says the name before `stats.rank_up`. The marks' layout (sizes, gaps, the 0.02 flow floor, 10 / 5 pips), the
  buttons' places (B = `button_size` 12 to 64, else 22) and `toggle_button=0` hiding both, the rank colours (`kenshi_colours.xml` `Greyed`,
  `ItemGrade1..5`, defaults `#444444 #d9ccbf #4099b3 #66fc80 #fceb0d #e60000`) and the stats rows' order and formats are the DLL's. The
  pair dummies' records: BUILDING `19`/`18`/`17-Nitoryu.mod` (mkI to mkIII: name, `Description`, `building group`), researches `20` to
  `22-Nitoryu.mod` (name, `description`, `category`).
- **Unknown**: the skill-difference formula the original calls (the port uses Meitou's `skill diff xp` factor); the extra root-Z clip set,
  the per-clip translation scale (1), the held back-guard window, the exact `dual_draw_hold` hand-off (the port: 45 % of the draw). None of
  the port is checked against the original in game.

## Harmony

- `Meitou.Simulation.Combat.CombatSystem.StartAttack` (prefix, postfix), `Meitou.Simulation.Combat.TechniqueChooser.ChooseAttack` (postfix,
  and called again for the pool draws): the attack choice, and the initiative ask's context.
- `CombatSystem.HasInitiative` (transpiler: its `CombatSystem.Eff` reads go through the port, adding pressure).
- `CombatSystem.LandBlow` (prefix, finalizer) and `Meitou.Simulation.Bodies.MedicalState.Rolled` (prefix): the same body part.
- `CombatSystem.ApplyBlow` (prefix, calling the method again for the flanker): the left blade onto a flank enemy.
- `CombatSystem.FollowArms` (transpiler: `Fighter.SetArms` goes through the port): left-hand fighting.
- `Meitou.Simulation.Production.ProductionSystem.TrainingXp` (prefix, skipping it at a pair dummy): the Pair Training Dummies.
- `Meitou.Game.Rendering.Characters.CharacterRenderer.Repose` (prefix, transpiler: the character, its layers and its clock) and
  `Meitou.Data.Characters.PoseScratch.Derive` (prefix): the pose engine edits local bone transforms.
  Meitou 0.46.2 uses per-thread animation layers and packed BoneLanes. Older builds use separate rotation and position arrays.
- `Meitou.Game.Host.HiddenHatLooks.WorldLook` (postfix): the second blade's look; `CharacterRenderer.IsPrepared` / `Warm`,
  `CharacterRenderer._content` and `CharacterContent.Fetched` by reflection.
- `Meitou.Game.Rendering.Characters.CharacterContent.AddSway` (prefix): the held blade stays out of the optional gear sway.
- `Meitou.Simulation.Bodies.HudTips.Lines` (postfix): `panel_pair_bonus=0`.
- By reflection, not patched: `CombatSystem.Eff`, `CombatTuning.Gap`, `XpService.ContinuousRate`.
- Registration surface: the data phase, `AddSkill`, `AddSystem` (`nitoryu` at the end: `ICombatDefenceFilter`, `ICombatSpeedFilter`,
  `IExperienceFilter`, `ICombatDefenceObserver`, `ICombatHitObserver`, `IWorldReady`; `nitoryu-blows` after the combat systems:
  `ICombatHitFilter`), stat modifiers, character save fields, `AddKeyAction`,
  `AddSettings`, `AddFrame` and `AddUi` (screen controls and overrides on the stats window, the HUD's portraits and item cells; overlay
  images; `UiNode.Tooltip`), `AddTranslations`, `DialogueSystem.Say`, `world.Post`, `IModDependents`.

## Port choices

- The blow filter is a system of its own after the combat systems, so it runs before every other mod's system at the end: a second-blade
  blow takes the second weapon's packet whole, and another mod's additions to the blow (the Elemental Enchantment port's element bonus and
  ward) must come after it, whatever the order in `mods.cfg`. **Observed** (sandbox, Elemental listed first): its Fire bonus was added to
  every second-blade blow. With that port, the second blade also gives off the element's systems and trail (its README "Second blade").

- The engine's fighter keeps only the back section's first weapon; the port builds the second as the engine builds the first (level x 0.01,
  maker, material). The engine hangs it at `back2` as its one sheathed mesh, with no drawn set, so the second blade's look swaps that mesh
  for its bare blade in the left hand and its sheath, when it has one, at `back2`. **Unknown**: that look not seen in game.
- Rolls come from the fighter, its attack number and the mod's purpose (the original draws `rand()` per thread), so a fight replays the same.
- The even pick's shared play counts are taken in the serial update, so a pick reads them as of the last tick.
- Cooldowns, flow, pressure and the last block are not saved (they start fresh after a load).
- Foreign control looks for a loaded assembly of the plugin's name (the original for a loaded DLL) and counts a swing as foreign when the
  attack choice did not start it.

## Missing

- **Marks on the name** (`[Marks] on_name`): the engine gives a mod no name label's place, so the marks always sit at `height`.
- **Tooltips**: the buttons' and marks' hints show in the game's tooltip, not the original's own panel (its size and placement).
- **Stats panels**: the original's rows are its own text widgets; the port draws labels in the game's standard fonts, shrinks the left
  panel's rows and the right panel's text to fit, and places `rank_in_title` by the caption font's measure.
- **Hotkey**: the original ignores Ctrl; Meitou's chord needs its modifiers exactly.
- **Settings sliders**: where the original gives no maximum the port's sliders stop at 10 (XP), 4 (pair weight), 30 (clumsiness), 5 and 10
  (speed caps), 100 (marks height). A change on the page takes effect at the next tick (not while paused).
- **Not modelled**: another mod's long dash mirrored onto the second blade hitting too (`mirror long dash` only starts the double-hit
  cooldown), `nitoryu echo`'s extra second-blade hits and the attack tail keeping the strike mode: a mod cannot add a blow.
- **Approximated**: "running" is speed above 1.25 x the walk speed; `sheathe_yields_to_jobs` skips while treating, picking up, putting down,
  looting or carrying (the original's task list is not fully known); the run phase locks to a game layer named `run lower` / `jog lower` when
  there is one, else runs free.
- **Not portable**: the original's game-version check (1.0.65), its duplicate-DLL and probe warnings, the `audioEvent` trace and the `[Test]`
  stage overrides.

## Shared co-op (Meitou 0.46.2)

Install matching builds on the server and clients. The server handles dual and any-weapon toggles. Observed matching toggles and stance on both clients, with dual attacks selected on the server. Observed a dual-wield strike against another player in Free Clans. Enable the original Nitoryu data on all peers.
