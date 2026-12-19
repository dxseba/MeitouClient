# Kenshi Rings for Meitou 0.37.0

Original Kenshi Rings 1.0.6 by xprvtt ([Nexus 2059](https://www.nexusmods.com/kenshi/mods/2059), [source](https://github.com/xprvtt/KenshiRing/tree/1.0.6)). GPL-3.0. Meitou adaptation by dxseba with OpenAI Codex (GPT-6). Uses Meitou and its bundled Harmony. Original item data, icons and inventory layout by xprvtt. The shared layout moves the eyes row and omits duplicate labels.

## Use

Back up your save. Enable KenshiRingMod.mod in Meitou and restart. Use only one copy. The Workshop package includes the original data. No RE_Kenshi plugin is required. Drag up to two rings into FINGERS and two into TOES. POCKET stores items without activating ring effects. The item descriptions encode effect name, chance and strength. Some effects harm the wearer or change squad membership. Try a separate save first.

Look for the ring vendor in bars in Bark, Blister Hill and Drifter's Last. Existing towns may take time to refresh. Before disabling, empty the added slots and keep a separate save with the mod enabled.

## Compatibility and beta limits

Use this alone or with the Meitou Extra Inventory Sections port using its default fallback layout. Disable the original layout option in that port if the Nexus Extra Inventory Sections Plugin is installed. Other mods replacing the character inventory can conflict. Single player only tested. If slots are missing, check the Meitou startup log for dxseba.kenshirings and duplicate mods.

Manual checks at 1280x720 covered the character and loot windows, ring and pocket transfers, save and reload, and combat with Master's Ring. The 14 active sections match the 1.0.6 setup. The original disabled dagger slot stays disabled.

The port uses native clothing rolls and deterministic effects. NPC selection, timing, healing and combat formulas can differ from RE_Kenshi. CharmShot uses a knockout. Conversion and soul transfers require a valid player squad and a successful recruitment. Observed at 1280x720 on 0.29.0 in a new world: all three vendors stocked rings. Purchases, resale, Blood Transfusion, Bloodsucker and Untouchable Soul worked. Bloodsucker can severely injure a patient. Untouchable Soul kills the wearer on successful recruitment. Unknown: existing town refresh, rare full recovery, animal effects and coverage across races.

## Build

Extract source.zip to mods/KenshiRings in the matching MeitouClient 0.37.0 tree. Run `dotnet build mods/KenshiRings -c Release`. From the repository root run `./mods/KenshiRings/Package.ps1 -Original <extracted-KenshiRingMod-folder> -Destination <new-folder>`. Use the 1.0.6 archive for the data. The build's empty placeholder .mod is replaced during packaging.
