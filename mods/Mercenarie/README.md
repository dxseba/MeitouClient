# The Mercenarie

Confirm contract acceptance requires a second click on the same offer within eight seconds. Show contract routes controls the active route overlay on the world map.

Port of *The Mercenarie* (Workshop 3798671709, plugin `GuildEscortContracts.dll`), from the DLL (Ghidra decompile, and its data read at the
addresses the code names), its `Options.ini`, `Localization/en.json` and `Guild Escort Contracts.mod` (a scratch FCS dump). The original is a
required item: its `.mod` carries the clients, caravans, scientists, wanted groups, chairs and factions. Nothing of it is shipped.

- **Contracts** from bartenders, and from clients who walk into your Guild Houses ("I am looking for a contract."): a board per town and day
  with an escort, a message delivery, a caravan escort, a scientific expedition to a ruin and, from guild level 1, a bounty hunt.
  - **Escort:** the client (civilian, merchant, soldier, family or mercenary squad) follows you to the destination town; paid on arrival.
  - **Caravan escort:** the Guild Trade Caravan (1-4 / 3-6 / 5-8 strong by distance) goes to the town and back; paid home.
  - **Scientific expedition:** the Lead Scientist goes to the ruin, researches two hours inside, and back; paid home.
  - **Bounty hunt:** a wanted group (2 to 6) waits near the destination; down them all, then report to the issuing bartender.
  - **Message delivery:** tell the destination's bartender "I have come to report a contract.".
- **Negotiation** from guild level 2: demand -20 % to +25 %; the client's budget is hidden; two attempts, then the last offer stands.
- **Guild progress:** Cats (scaled by the Contract rewards setting, 50-150 %), Guild XP, levels 0-10, prestige past level 10, reputation per
  town; the Cats to XP exchange (10000 Cats: 120 XP). Guild window: Shift+J (the original's J is Meitou's Rescue key).
- **Real estate:** select a standing town house for sale (not a ruin: every one in The Hub is): **Rent this building** (weekly rent, first
  week at signing), **Buy out** (ten weeks), **End lease**; unpaid rent becomes debt and a week of debt ends the lease. Buying outright is the
  game's own house purchase.
- **Guild Houses:** select a building you own: **Define guild building** (level 3: one; level 4: three; one per town). With a Client Chair and a
  Waiting Chair inside it is operational and a client comes in once a day.

## Facts (Verified: decompile of `GuildEscortContracts.dll` and the DLL's data, unless marked)

- Types (`FUN_1800e60d0`): 0 escort, 1 caravan, 2 expedition, 3 bounty, 4 mail; caravan and expedition are round trips.
- Escort, caravan, mail price (`FUN_180033860`, offers tagged `;PRICE85;`): base 2500 / 3000 / 1500 + 130 / 90 / 75 Cats a km (km = 1000
  units, `DAT_1803eb0d8`; at most 100000), + 5 % per group entry past the first (at most 25 %; not mail; a multiple mail +1/3), x danger
  100 / 115 / 135 / 160 / 200 % (danger 1-5), +20 % for a flagged contract, at most 100000.
- Expedition and bounty price (same function, older path): 3750 + 50 a km, x danger 1 / 1.25 / 1.6 / 2.1 / 2.8 (`DAT_1803d4cb0`), x tier
  1 / 1.25 / 1.6 / 2 (`DAT_1803d4ca0`), +20 % flagged; at least 3000 / 1000 (escort 1000, caravan 2000, mail 750 on that path).
- Negotiation -20..+25 % (`DAT_1803d1e90`); the reward setting is clamped to 50..150 % and applied rounded (`FUN_180027670`).
- XP (`FUN_180017860`): base 35 / 45 / 60 / 35 / 25, + km travelled / 5 (round trips doubled; 40 from 200 km), x danger 1 / 1.1 / 1.25 /
  1.5 / 1.75 (`DAT_1803d3868`), +10 with no losses, + 0.5, floored.
- Levels (`FUN_180017410`, `DAT_18038f3f0`): 300, 800, 1550, 2550, 3850, 5500, 7500, 9900, 12750, 16100 XP for levels 1-10. Cats to XP
  (`FUN_180017470`): whole 10000-Cats blocks, 120 XP each.
- Generation (`FUN_180117740`): distance tiers near / medium / long; caravan size 1-4 / 3-6 / 5-8 by tier; escort clients from templates
  880101 / 880103 / 880105 / 880107 / 880109; expedition 880121; caravan 880080; bounty groups 881602-881606.
- Unlocks (`en.json`): bounties at level 1, negotiation at 2, one Guild House at 3, three at 4; a Guild House needs a Client Chair (880130)
  and a Waiting Chair (880131); bonuses change money and reputation, never XP.
- Real estate: a lease pays a weekly rent (`estate.rent_payment`), the first week at signing; a buy-out costs ten weeks (`FUN_180208b00`,
  `rent x 10`); debt blocks another acquisition; ownership moves by `Ownerships::addOwnedObject` / `removeOwnedObject` (no emptying).
- **Unknown** (engine choices): the danger (the original reads road segments and region risk from `pricing-roads.dat`; the port counts sites
  hostile to you within 5 km of the straight route), the tier bounds (20 / 45 km), deadlines (a day per 20 km plus one), the client's hidden
  budget (up to +15 %), the flagged chance (town reputation / 4 %), reputation steps (+-5), the rent amount (the port uses a tenth of the
  game's sale price; the original reads its own per-material tables), research time (2 h), straight distances instead of roads.

## Contract board

**Verified** from the 30 Nov 2026 DLL (`FUN_180178710` builds the board, `FUN_1801533b0` lays it out with the `board.design.*` texts,
`FUN_180145d40` the type table, `FUN_180446580`/`5c0`/`600` the colours) and `gui/gfx/MercenarieBoard77.xml`; **Observed**: the store screenshot.
- Design units: a 1536 x 928 window, centred; every place and size x s, rounded (+0.5): s = min((screen height - 48) / 928, (screen width -
  32) / 1536), and above 0.85 s becomes max(0.85 s, 0.85).
- Skins: `Board77Frame` (the window), `Board77Panel`, `Board77Card`, `Board77Gold`: nine-slice parts and a tiled centre of
  `MercenarieNegotiationPlate74.png`. Colours: cream text (0.88, 0.85, 0.79), gold (0.90, 0.71, 0.42), bronze rules (0.44, 0.37, 0.25).
- Header: emblem (plate region 48, 52, 76 x 94) at (14, 5, 62 x 77); "T H E   M E R C E N A R I E" (92, 26) size 20; title (460, 7) size 44;
  "COMMAND POST" (464, 61) size 17, gold; rule at y 89; close (1460, 14, 44 x 46).
- Offers (8, 106, 442 wide): cards 418 x 106 from y 52; icon (18, 26, 52 x 52) from `ContractIconsV6.png` (96-pixel cells: escort 0, caravan
  1, expedition 2, bounty 3, mail 4, long distance 5, danger 7); destination (90, 2) size 22; type (90, 39) size 14, gold; reward right-aligned
  (206, 64, 198 wide) size 22, gold. Type colours: escort (55, 210, 54), caravan (205, 146, 65), expedition (57, 205, 235), bounty (206, 76, 83),
  mail (210, 183, 98).
- Map (460, 106, 688 x 740): `GuildEscortMap.png` (2048 x 2048) at (8, 42, 672 x 666), wheel zoom and drag; origin marker
  `GuildEscortCityGreen.png`, destination `GuildEscortCityRed.png` (68 x 68) with `Board77Card` name tags (140 x 28); the route as 7 x 7 dots
  (1, 0.78, 0.18); "ITINERARY" and the distance above, two hints at y 710. Map points: the game map's projection (`MapScreen::worldToMapCoords`).
- Details (1156, 106, 372 wide): info cards (12, y, 348 wide) at y 48 / 130 / 218 / 304, 82 / 88 / 80 / 80 tall (type, route, danger, group),
  icon (6, 14, 48), text (68, 4); danger marks 5 x 23 at (152 + 34 i, 43), lit (0.84, 0.16, 0.25), unlit (0.30, 0.29, 0.26). "ESTIMATED REWARD",
  then reward cards at y 433 / 519 / 587 / 653 (reward, Guild XP, reputation, bonuses), icons from `GuildMenuIcons.png` (cells 434 x 454 at
  x 434 i, y 135: house, scroll, building, group, coins).
- "Select this contract" (`Board77Gold`, 464, 862, 678 wide; 334 beside a second button at 808), dark text (0.09, 0.08, 0.04).
- The original ships its own serif fonts (`Basic76Serif*`); a Meitou mod cannot load MyGUI fonts.

## Finger skeletons and the body sliders

- The original's `.mod` gives Greenlanders (`17-gamedata.quack`) and Scorchlanders (`18019-gamedata.base`) `male mesh` / `female mesh`
  `character/articulated/human_{male,female}_fingers.mesh`. Their skeletons have 60 bones: the human skeleton's 30 (same handles, names and
  parents) plus 30 finger bones; they link `male_skeleton.skeleton` / `female_skeleton.skeleton` (**Verified**, `.mod` and skeleton dumps).
- Kenshi shapes a body (height, frame, leg length, shoulders, arm bulk, hands, chest, breasts, stomach, waist) only on a 30-bone skeleton: the
  proportions function (`@14052e6c0`) compares `Skeleton::getNumBones` with 30 at `@14052e878` (**Verified**, disassembly of the 1.0.68 exe).
  Meitou has the same gate (`CharacterRigs`, `CharacterShape.HumanBoneCount`). Posture, shoulder set and neck position are animations and
  work on any skeleton (**Observed**).
- The plugin lets its skeletons through that gate: it pattern-checks the gate in `updateProportions`, hooks `Ogre::Skeleton::getNumBones`
  (KenshiLib `AddHook`), and when called from that gate on a 45-bone `human_{male,female}_fingers.skeleton` whose bones match its name and
  parent tables (a female variant for bones 23-29), returns 30; else the real count (**Verified**, 30 Nov decompile `FUN_18021e430`,
  `FUN_18021e320`, `FUN_18021e000`). The 4 Dec DLL logs "actual bones=45 or 60" and also names `tmtrn_{male,female}_fingers.skeleton`
  (**Verified**, strings; its code not decompiled).
- Port: a Harmony transpiler on `CharacterRigs.Shape` and `Reshape` replaces their one read of `SkeletonRig.BoneCount` (`ArticulatedRigs`):
  a skeleton with the bones of one of those four files gets 30, when the file has 45 or 60 bones, its first 30 named and parented as the
  linked vanilla skeleton's, and each further bone parented to an earlier one (the port's own check: the plugin's tables are not ported).
  It logs which files pass; a missing method or a changed gate is logged and leaves the gate as it is.
- **Observed** in game on Meitou v0.26.3-nightly.20261205.2 (new Wanderer game, female Greenlander, character editor, 1600 x 900): vanilla,
  the sliders at maximum reshape the body; with the original's `.mod` (with or without the port before this change) they change nothing but
  posture; with the port they reshape it as in vanilla, and the character keeps the shape in the world, feet on the ground. Logged:
  `human_male_fingers.skeleton (60 bones) takes the body sliders; human_female_fingers.skeleton (60 bones) takes the body sliders`.

## Port

- Guild window: the contract board above, drawn from the installed original's files (nothing shipped; plain panels without them), on the
  popup layer. Texts in the game's standard font (the brand and title in its painted capitals), labels from the original's `Localization`
  catalog in the game's language. The port's differences: the tier label is the distance tier; the second button opens the port's
  negotiation strip (from level 2); the route is drawn straight; the fourth reward card (bonuses and tips), the category filter, the reroll
  button and the pager are left out (not ported). Contracts, History and Guild are the port's own pages in the same frame (the original's
  guild management window is not ported).
- Names: the original's records are written in French (**Verified**, `.mod` read). It ships record catalogs `locale/<code>/gamedata.po`
  (de_DE, en_GB, es_ES, fr_FR, pl_PL, ru_RU; Kenshi's game-data catalog format: `#:` the record's string id, a `:n` suffix for its further
  texts, `msgctxt` "TYPE,name,field", one record per entry; **Verified** by reading all six). None of its DLLs names them (**Verified**, strings).
  The port shows each listed text by record id and field in the game's language (its folder, else one of the same language, else en_GB;
  `AddText`, display only): 351 texts in English, among them the 14 guild armour pieces and their descriptions. A record text the catalog does
  not list and that matches a `Localization/fr.json` value (accents, case and spacing aside) is shown as that key's value in the game's
  language, else English (the Guild Armour research of `Holy Nation Mercenary Plastron.mod`).
- Groups: `PopulationSystem.SpawnPlatoon` tagged with `Platoon.ModTags`; clients, caravans and scientists follow you on `StartContract` with
  the vanilla Bodyguard package (`5090-gamedata.base`), ended with `EndContract`. The squad id is not saved (a load gives squads new ids):
  the tag finds the group again, which then follows anew; the member count it started with is kept.
- Real estate through `FixtureRegistry` internals by reflection: the lease uses the purchase's take-over (`FixtureRegistry.TakeOver`) without
  the purchase's emptying, camp clearing and eviction (as the original's ownership move); ending it sets the property's `Owner` and `Purchased`,
  the fixtures' `Owner`, clears `_ownedProperties` and reopens it to the public. The game saves the owner as for a bought house. Intact houses
  only (a ruin's take-over makes a construction site that has no inverse). A renamed member turns leases off, logged.
- The panel offers RENT only for the building the HUD shows (`PlayerState.InspectedBuilding`) when the simulation finds it leasable (a sale
  price for the player, a property, not a ruin), published in the guild's view with the weekly rent (the button's tooltip). The guild system
  is an `IPausedCommandHandler` and the lease commands `IPausedCommand`s: the offer follows a selection, and a lease, its end and a buy-out
  apply, while paused, as the game's purchase does.
- Leases, **Observed** in game on Meitou v0.26.3-nightly.20261204 (new Wanderer game): The Hub's Small Shack `20.32:22-Newwworld-INGAME` is
  a ruin (panel Condition 0; 1500 Cats, the engine's ruin price 0.375 x an intact shack's 4000; the wiki export lists all 19 houses for sale
  in The Hub as ruins) and shows only the game's purchase. Builds before the offer showed RENT on any town building not the player's and
  refused it ("Real estate operations are unavailable"). Squin's intact Longhouse `18.35:25-rebirth-INGAME` (19200), paused: RENT took 1920
  Cats and made it the player's (private, END LEASE, BUY OUT 19200 Cats); END LEASE gave it back to the Shek Kingdom with the Cats unchanged,
  the panel as before the lease (for sale 19200, Private, RENT). The offer also shows with the clock running. No mod fault logged.
- Guild House chairs are the player's finished `BuildSite`s whose `Parent` is the building.
- One Harmony patch: the body-slider gate above. State in the mod's sidecar (JSON, infinities as named literals: a Guild House with no
  client yet holds `LastClient` -Infinity). Before the world's first command the spawn counter goes past every number in the mod's group tags, so a new tag never repeats a
  group that a save from an older build kept but its sidecar does not know (logged when it moves).
- Saving, **Observed** in game on Meitou v0.26.3-nightly.20261204 (define a Guild House, save, load): builds before the named literals failed
  every save from defining a Guild House until its first client (`save data not written`: System.Text.Json refuses -Infinity). Meitou then
  keeps the mod's earlier file: a new game's save had none (the load: level 0, no houses), a loaded game's save kept the loaded save's file
  byte for byte. With them the save writes the house, and the load shows it ("ABANDON GUILD HOUSE", the Guild page) with the XP. `mod-check`
  PASS 400 ticks on a save holding the old file and a tagged group (counter 0 -> 1, logged). Builds that saved the squad id failed an
  accepted escort at the first check after any load ("the client is dead", the client alive); now the escort stays in progress across two
  loads (the first of a save still holding the old id), the client follows the walking leader, and cancelling it ends the follow.

## Missing

- Removing the mod during a lease leaves the house the player's (the lease record is the mod's); not avoidable without an engine hook.
- A save made by an older build while a Guild House had no client holds the guild of the last load (or none): XP, houses, contracts, history
  and leases since are not in it and cannot come back. A leased house stays the player's, rent free; a lost contract's group follows until its
  contract runs out at the deadline and pays nothing.
- Ending a lease stores the house's Open to public flag as true (`FixtureRegistry.SetPublic`); before the lease it had none, so the
  residents' own setting applied (`PublicOf` null), and the engine's stranger and crime checks read the stored flag first. **Unknown** in game
  (from the code; the panel shows Private before and after).
- Body sliders: the `tmtrn_*_fingers` skeletons are not in the installed original (none logged), so untested. **Unknown** in game: the
  male and Scorchlander bodies (the male skeleton passes the check, logged).
- Not ported (rules not in the decompile in a usable form): bonus requests, delegation, tax collectors and raids, payroll, the original's own
  escort AI (pause lines, pace) and road routes, blacksmith orders, guild gear, the guild management window, the localisation of the port's
  own texts. **Observed** (screenshots of a new game in The Hub, 1600 x 900 and 1920 x 1080): the board, the negotiation strip and the Guild
  page draw as above. **Observed** (0.26.3-nightly.20261204): accepting an offer, the Cats exchange and defining a Guild House work.
  **Observed** at 1280 × 720 with accelerated scenarios. All five contract types paid out. A discount improves reputation only on acceptance. **Unknown** board zoom and drag.

**Verified** in 0.28.1. The accepting character persists across loads by lasting id. Older contracts without a guide fall back to a living player. The bounty marker follows the tagged group until reporting. History records the actual payment after reward scaling.

## Meitou 0.39.1

Anchor the bench press pose to the bench and turn off terrain foot placement for its lifting clips. Display stored weapons on selected three-slot racks and use fill meshes for ore hoppers, material pallets and plate racks. Other furniture types and moving barbell parts are not covered.

A board excludes an active contract of the same kind and route and any matching contract closed today. New history rows retain both settlement IDs. Legacy rows fall back to town names. The simulation rejects stale offer keys. Existing accepted contracts remain payable.
