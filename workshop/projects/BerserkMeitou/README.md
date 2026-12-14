# BerserkMeitou

Generator for a data patch over the BERSERK workshop mod (Guts and Lady Fernese, workshop 2217031107). It reads the user's own copy
of BERSERK and Kenshi and writes `mods/BerserkMeitou` into the install; no assets from either are in this repo.

Builds against a [MeitouClient](https://github.com/VlcekM/MeitouClient) checkout: a `MeitouClient` folder next to this repository,
`MEITOU_CLIENT_PATH`, or `-p:MeitouClientPath=<checkout>`. It uses the engine's `Meitou.Data` readers and writers.

```text
dotnet run -c Release --project BerserkMeitou [<BERSERK folder>] [<output folder>]
```

Then enable `BerserkMeitou.mod` after `BERSERK.mod`.

## What it changes

- **Guts's iron arm is a prosthetic.** BERSERK gave it as ARMOUR ("Mercenary ARMour", slot 6) worn over a whole left arm. The patch
  adds the LIMB_REPLACEMENT `Guts's Iron Arm (left)` (slot 50, fields from vanilla Skeleton Arm (left) as Newwworld then rebirth.mod
  set them, so its footprint is the limb slot's 2 x 6 and its icon shows there; 250 HP, +10 unarmed), removes
  the armour from both GUTS characters' `clothing` and fits the arm through `robot limbs` (level 100). The original arm mesh ends at
  Y 12.77 while a fitted arm hides the body's arm below 13.83, so `GUTSIronArm_L.mesh` adds a cuff cut from the GUTS body's left
  upper arm, textured from the nearest arm vertex.
- **Fernese's cape has its lining.** `CapeDIFF.dds` paints a purple lining no triangle used; the cape is drawn double-sided, so its
  inside showed the white outer cloth. `FerneseCapeLined.mesh` adds a reversed copy of the outer shell, 0.02 inside it, mapped onto
  the lining panel.
- **Berserk cape's tear is closed.** BERSERKCape.mesh has a hole in its back (open edges round an empty UV area) that showed the armour;
  `BERSERKCapeWhole.mesh` fans those edges to a centre vertex.
- **Lady Fernese's armour is an item.** BERSERK modelled it onto her race's body (`FerneseHerself.mesh`), so it could not be taken off
  or protect her. Her race now uses `FerneseBody.mesh`: the Greenlander female body as the load order merges it (its mesh
  and skin can come from other mods, e.g. a body mesh mod and KawaiiClothes' skin with underwear; UV V >= 0) with her own head and neck skin (V < 0,
  where a body samples its HEAD texture), so her face still fits; the vanilla body-shape poses are dropped. Her old mesh without head
  and neck skin, 0.04 out along its normals, is split by each triangle's heaviest bones into three ARMOURs: `Holy Iron Chain Knight
  Armour` (body, slot 5: torso and arms), `... Tassets` (legs, slot 6) and `... Greaves` (boots, slot 9), split by `BodyRegions`:
  arms and hands with the body armour, the rest by height (below Y 5.0 boots, below 10.6 legs). Her own part map `FerneseMask.png` is
  painted by the same rule 0.12 lower, 0.6 at the knee so the skin reaches inside the greaves' rim (white 0x1 torso, red 0x2 arms, green 0x4 hips, blue 0x8 shins; neck and head none), so each
  piece hides the body under it and its edge overlaps the skin, worn alone or together; skinned to her skeleton, the pieces follow her height, build and breast size. They wear her old body texture with `AnyNORM.dds`, as `AnyNORMracespecial.dds`'s
  alpha is below the worn-item clip everywhere; their icon cameras are centred on each mesh (`IconFraming`). Lady Fernese starts
  wearing all three. Her race's `editor_data_Patriot.xml` offers only grey skin tones (her old body was the armour texture); the copy
  `editor_data_Fernese.xml` gives pale, warm skin tones (the body texture is tinted by them) and a slim female body: breast size 135..150, breast height 70..95 and spacing 70..92 (hers sat high and far apart),
  stomach 60..72, waist 15..45, arm bulk 70..88, hips 100..112 (they also widen the lower abdomen), legs bulk 92..106.
- **Gear at the base game's top tier** (`GearStats`). Every BERSERK and Fernese armour takes the defence and stat fields of the base
  game's strongest piece for its slot, ranked by Masterwork cut + blunt with Meitou's `ArmourPiece.Create` (Crab Armour for Berserk
  Armour; Samurai Armour, Legplates, Boots and Helmet for the rest), keeping its own weight, coverage and look. BERSERK's own (cut and
  blunt def bonus 0.9, dexterity and damage 1.5) were far above any base-game armour. GUTS, Berserk GUTS and Lady Fernese wear
  Masterwork (`armour grade` 5, no upgrade roll); Master Smith and Sacred Forge make their models at level 100 (Meitou, as Cross does,
  BERSERK's 40); Fernese's rapier gets a top katana-class cut (1.15, minimum cut 1). Checked with `CharacterGenerator.Generate` on the
  full load order: armour quality 95 (Berserk Armour 90% cut / 66% blunt, the others 81% / 62%, helmets 90% / 63%), weapons level 100.
- Berserk Cape's copied backpack description is replaced; Lady Fernese's race takes the vanilla human male skin files instead of
  KenDollMen's, which BERSERK does not depend on.

Checked in Meitou (`--sandbox --sandbox-character GUTS` / `"Lady Fernese"`, 2026-11-19): the arm is fitted (Left Arm 250 HP), the
Fernese cape shows its lining, the Berserk cape has no hole, and Lady Fernese shows her face with the armour on and a body without it. Not checked in the original game.

## Workshop

Published unlisted as [3842453141](https://steamcommunity.com/sharedfiles/filedetails/?id=3842453141), requiring BERSERK (2217031107),
KawaiiClothes (1389676984) and VanillaRace4CharactersEmotions (3791607178). `workshop/` holds the page text, preview and the scripts
that drive the running, signed-in Steam client through `steam_api64.dll` (no login of their own). Run them from a folder with a
`steam_appid.txt` of `233860`:

- `ugc_upload.py <title> <description> <content folder> <preview> [<item id>]`: creates or updates an item; `UGC_VISIBILITY` (0 public,
  3 unlisted, default 3) and `UGC_NOTE` (change note). Works with Kenshi's own DLL.
- `ugc_query.py <item id>`: title and visibility. Kenshi's DLL.
- `ugc_deps.py <item id> <required id>...` and `ugc_children.py <item id>`: add and list required items. Need a newer DLL than
  Kenshi's (UGC interface 014, e.g. Facepunch.Steamworks 2.3.3's, signed by Valve) given in `STEAM_API_DLL`; not committed.
