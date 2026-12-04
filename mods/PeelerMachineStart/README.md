# Peeler Machine Start (port)

Port of *Peeler Machine Start* (Workshop 3796118486, author not named in the item, RE_Kenshi plugin; no licence file or notice in the item), from
the plugin's own C++ source shipped in the item (`PeelerMachineStart.cpp`) and its `.mod`. The original's `PeelerMachineStart.mod` is a required
item: it is the game start "Inside Peeler Machine". This port replaces only its plugin.

The marks below are about the original's facts. **Observed** in game (Meitou 0.26.0, new game, 1280 x 960, `--new-game "Inside Peeler Machine"`):
the character is put in a Peeler Machine, the clock reads 22:45 and blood 50, then John Kenshi dies within seconds. Without the port he dies too
("has died from blood loss"). In Meitou 0.26.3-nightly.20261204 he dies of blood loss at tick 148 (about 5 s after being placed), blood at
0 and his stumps at -5 of 5. The original's code kills him the same way (**Verified** by disassembly, Meitou `docs/game/character-stats.md`):
he stays a Greenlander (the forced Deadhive Worker race is not playable), so strength -100 leaves a blood capacity of 0; the next bleeding
step takes the plugin's blood 50 back to 0; and the rack stretches his stumps until they bleed. The Workshop description's "fogman, all
parts at 50 hp" fits a Deadhive Worker, which the start does not give.

- **The start's data (original's .mod, unchanged).** Money -25,000,000, -100 relations with every listed faction, a forced race, one squad led by
  "John Kenshi" with -200 starting health on three body parts and -100 stats, and two start towns. Meitou reads all of it as any game start.
  **Verified** (record dump of the `.mod`); **Unknown** in game.
- **Which games.** Only a new game of this start: a load or an import never acts (`IWorldReady`, `world.Start.Kind`). The plugin read the chosen
  start's id from the new-game signal; the API gives no start id, so the port knows the start by the player squad's template
  (`12-PeelerMachineStart.mod`, or the start record itself) or a member made from `13-PeelerMachineStart.mod`. **Observed** (engine source: a start
  squad keeps its template).
- **Into the machine.** Once the character editor is confirmed, each tick looks for the nearest Peeler Machine (BUILDING `96396-Newwworld.mod`) with
  no occupant within 4000 units of the player's character (the first selected, else the first of the active squad), for up to 600 ticks (20 s of
  game time; the plugin counted 1200 frames). It is put in with `Fixtures.Imprison`, which locks it, so the rack works on them. **Verified** (source
  constants; the record is "Peeler Machine" in rebirth.mod); **Unknown** in game.
- **Then.** Time of day 22:45, keeping the day; blood 50. **Verified** (source).
- **First knock-out.** The first tick after placing that the character's knock-out timer is above 0, it is set to 0.00001 (once). **Verified**
  (source); what that does in game is **Unknown**.
- **Clock: Harmony.** The API has no way to set the time of day (the host copies its clock into the world before each tick), so a Harmony prefix on
  `WorldSession.SimulationTick` sets the session clock's hour at the next tick. Without that method the time is left as the start's.

## Missing

- Waits for the character editor to be confirmed; the plugin acted as soon as the game world updated with a selected character.
- The plugin also called the machine's operate on the character; Meitou's rack runs on whoever is in the cage, so the port only imprisons.
