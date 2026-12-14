# Universal Animation Patcher (port)

Port of *Universal Animation Patcher* (Workshop 3849648370, RE_Kenshi plugin, no published source); behaviour read from its DLLs, code our
own. The original's files are not needed.

- **Patch**: in Meitou's late data pass (`IModDataPhase.EditLateData`, after every mod's data and data phase are merged), the Greenlander's
  `animation files` whose ANIMATION_FILE has a `male animation` or `female animation` path are the packs. Every RACE a mod defined (not
  one of the game's own data files, `LoadOrder.BaseFiles`) that no ANIMAL_CHARACTER names in its `race` list gets the packs it lacks,
  in the Greenlander's list order and with its reference values; a `single gender` race gets only packs with a male animation. One summary
  line goes to the mod log.
- **Verified** (original `UniversalAnimationPatcherBoot.dll` and `UniversalAnimationPatcher.dll` of 2026-12-04, disassembled): the boot DLL
  hooks `GameDataContainer::load`, `GameDataManager::postProcessingTheDatas` and `GameWorld::initialisationGameData`; once the game's last
  core data file has loaded it records each RACE's `animation files` (the "vanilla" races), and the patch runs at the data post-processing.
  The patch takes the Greenlander (`17-gamedata.quack`) `animation files` not in its recorded list, naming an ANIMATION_FILE (type 112)
  whose `male animation` or `female animation` is not empty; animal races are the `race` references of ANIMAL_CHARACTER (76) records; each
  RACE (7) not recorded and not an animal race gets each such pack it does not hold (`findInList`), skipped for a `single gender` race when
  the pack has no male animation, added by `addToList` with the Greenlander reference's three values. `config.json` `debug` turns on a
  main-menu button, *Auto Animation Patch Menu*, opening *Animation Patch Diagnostics* (races and their packs, packs and their races, each
  marked included with the race, added by another mod or added by the auto patcher), in 9 languages.
- **Verified** (record dump of the install's `gamedata.base`, `Newwworld.mod`, `Dialogue.mod`, `rebirth.mod`): the Greenlander has no
  `animation files` in any of them, so every Greenlander pack in the merged data is a mod's. The port therefore keeps no snapshot: it takes
  all of them, and a race counts as vanilla when one of those files defines it.
- **Observed** (Meitou 0.26.3-nightly.20261204, new game, mods CMGrave, Healing Pod and Northern Hive Race): "Greenlander packs=2, animal
  races=23, patched races=4, race/pack pairs added=8" and "late data pass changed 4 record(s)"; the four single-gender Northern Hive races
  each got both packs (both have a male animation), and the game loaded into the world.
- **Deliberate differences**: the patch also sees races and packs other code mods make in their data phase. The diagnostics window and
  its translations are not ported (Meitou's mod API has no main-menu window); the summary is in the mod log.
