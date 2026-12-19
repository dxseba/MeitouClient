# Craft a Skeleton (port)

Port of *Craft a Skeleton!* (Workshop 3779513209, 0.2.0 by Lothric-Tech,
[source](https://github.com/Lothric-Tech/Craft-a-Skeleton-Kenshi), GPL-3.0-only); behaviour read from its source, code our own. The
original's data (`CraftASkeleton!.mod`) arrives with it as a required item and loads unchanged; its RE_Kenshi plugin is never loaded.

- **Deploy**: every 2 s of game time each Undeployed Skeleton lying loose as a stack of one becomes a character of the skeleton template in
  the player's active squad at its spot (`PopulationSystem.SpawnIntoPlayerSquad`, `SpawnOptions(IgnoreCaps: true)`; rings 2-12 units round it
  when that point is not walkable). It is named "Skeleton", says one of the original's 72 reboot lines in a speech bubble
  (`DialogueSystem.Say`) and the chassis is used up. With no squad or walkable point the chassis stays and is tried again at the next scan.
  The active squad is the engine recruit's: the cached active squad, else the first selected player character's, else the first led squad.
- **Verified** (original source `CraftASkeleton.cpp` 0.2.0): item `CAS_ActivatedSkeletonChassis`, template `19-CraftASkeleton!.mod`, name
  `Skeleton`; scan every 2.0 s of main-loop time, not while a save loads, of up to 1000 ITEM objects within 250 units of the camera centre; an
  item deploys when on the ground with quantity 1, once per handle; the character comes from `createRandomCharacter` (player faction, the
  item's position, the faction's `choosePlatoon`, the template, age 1.0; no size caps), then gets the player faction and squad, the name, the
  item's floor, a navmesh-safe position and a fresh AI action; the chassis is destroyed; a failed spawn keeps it for a retry. The line is
  `sayALine(line, force=true)` with index `(GetTickCount ^ event x 2654435761 ^ session count x 2246822519) mod 72`.
- **Verified** (record dump of the Workshop `CraftASkeleton!.mod`): it defines the Skeleton Assembly Cradle (`10-CraftASkeleton!.mod`),
  research *Artificial Life Construction*, Skeleton Component Storage, the parts (Repaired CPU Unit, Artificial Personality Core, Standard
  Systems Package, Standard Skeleton Frame, Skeleton Activation Core, Dormant Skeleton Chassis, Undeployed Skeleton) and the CHARACTER
  `19-CraftASkeleton!.mod` "Crafted Standard Skeleton", and edits the *ancient lab* and *ancient lab ruins* vendor lists (Old CPU Units).
- **Deliberate differences**: the simulation has no camera, so every loose chassis in the world is scanned, not those within 250 units of
  the camera; scans run on game time, so nothing deploys while paused (whether the original's main-loop time runs while paused is
  **Unknown**). The line is picked from the tick and the chassis id instead of the clock, so a replay says the same line. A chassis in a
  building's item slot is not loose and does not deploy. The spawn takes a ground point, not the item's floor: a chassis dropped on an upper
  floor is **Unknown** here.
- **Observed** (Meitou 0.26.3-nightly.20261204, new game, `place-item`): one Undeployed Skeleton laid 12 units from the lead became
  "Skeleton" in the squad bar within the next 2 s scan, standing where it lay, with its line in a bubble over it, then its name tag; a stack
  of two beside it stayed on the ground.
- **Without the original**: no template is found; the mod logs it and does nothing.
