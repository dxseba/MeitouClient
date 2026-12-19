# MeitouClient 0.28.1 verification

## Using the packages

Each published folder includes source.zip with the project, linked C# files and build instructions. Choose individual folders. Keep the original data mods listed in their READMEs. Load MapMarkers and MeitouWantedMap before MeitouBestMinimap when used together. Choose one of ActionRpg and DirectControl, and one of AttackSpeedUncapped and DesolationSystem. Avoid duplicates with subscribed Workshop copies.

## Workshop reports and changes

**Observed** in [Workshop comments](https://steamcommunity.com/id/dxseba/myworkshopfiles/?appid=233860). **Verified** fixes below cover compilation and startup unless a narrower check is stated.

- [Cheat Menu](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650372), [Director Panel](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650517), Desolation System and [SlaverMod](https://steamcommunity.com/sharedfiles/filedetails/?id=3845651170) select the current overloads. Cheat Menu handles town IDs and inspected NPCs. SlaverMod uses the current squad transfer for prisoners with faction and capacity checks.
- [Gear Compare Alt](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650670) uses the current tooltip arguments. [Best Minimap](https://steamcommunity.com/sharedfiles/filedetails/?id=3845649700), crafting search, saber lighting, Force Awakening and CloakSlot target the new UI and simulation methods.
- [Action RPG](https://steamcommunity.com/sharedfiles/filedetails/?id=3845649512) suppresses the initial false hit marker. It and [Direct Control](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650498) handle locked cursor movement separately and keep physical button state in sync. [Recruit Markers](https://steamcommunity.com/sharedfiles/filedetails/?id=3850524377) checks faction, race, subrace and squad eligibility. Dialogue prices and relationship conditions remain unchecked.
- [Brutality](https://steamcommunity.com/sharedfiles/filedetails/?id=3838915159) uses the new capture, container, HUD, shader and debris paths. Wet pools reuse terrain samples and simplify distant meshes. **Unknown** actual frame-rate gain.

## Graphical checks on autosave0

**Observed** in isolated 0.28.1 sessions with the four ports. Some original save dependencies were missing. Named saves went to a separate MEITOU_DATA_DIR. The original slot was left untouched.

- [Happy Families](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650757) preserves juvenile proportions outside the adult editor and supplies neutral defaults for missing inherited values. Family tree opened. With a temporary higher faction limit and accelerated dates, Spade was born to Soto and Tutan. Height progressed from 70 to 94.74 to 119.48 and remained stable as an adult. **Verified** on isolated saves. A pregnancy survived reload, as did the newborn, half-grown and adult looks. Scratch was born naturally in reused slot 185.4 and reloaded in slot 13 with the same permanent id and both parents. Benjie previously had id zero. An exact unique newborn match restored the family, and growth resumed. **Unknown** original Lua pregnancy import and ambiguous legacy records.
- [Squad Autonomy](https://steamcommunity.com/sharedfiles/filedetails/?id=3844431127) assigns a nearby finished home in an owned outpost when missing. Production ran Labour at home with Storm House. Labour controls were readable at 7680 x 2160. **Unknown** sustained work cycles.
- [Mercenarie](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650896) keeps the accepting guide by lasting id. Discounts grant reputation on acceptance. History records the scaled payment. Bounties use Dust Bandits when the leader lacks a faction. The native map showed the moving bounty and expedition markers at two zoom levels.
- **Verified** on separate 1280 × 720 runs. Squin to The Hub mail paid 2824 Cats and the returning caravan 4589. Squin to Admag escort paid 6287, including a negotiated 5% increase. The Hub expedition completed two game hours of research at Holy Military Base and paid 6774. The bounty near Stack paid 5743 on reporting at The Hub. The active groups followed ordinary movement orders. Setup used temporary contract commands, a higher family cap and diplomacy changes. Debug healing followed an ambush. Reports used the mod command near the bartender. Full dialogue and default-difficulty balance remain unchecked.
- **Verified** by comparing both mods’ save files byte for byte after reload and resave for Reborn, AdultFinal, Returned and BackHub. History, rewards and family data matched. Original-mod imports and non-default payout scaling remain unverified in play.
- [Nitoryu](https://steamcommunity.com/sharedfiles/filedetails/?id=3845650929) clears stale pose and parry history after gaps or time reversal. Both blades appeared on the back and the second blade was drawn in combat. **Unknown** full animation coverage.

## Validation

**Verified** before the four revisions with Meitou.Tools mod-check on autosave0. Groups of 95 and 2 matched for 600 ticks in two single-thread runs and a four-thread run. This checks simulation consistency only. The revised ports were rebuilt and checked graphically as above.

**Observed** public pages or indexed snapshots for all 97 Workshop entries in Workshop.csv. Older comments and recent changes can be missing. The DLL set includes standalone CloakSlot instead of the BERSERK data patch.
