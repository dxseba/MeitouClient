# Brutality for stock MeitouClient

**Verified** in 24.1.6 on Meitou 0.55.1 with two co-op clients and TimeLight Bounce 1.1.6. Both clients received matching wound and scar data. Update the server and all clients together and restart Meitou.

**Observed** with TimeLight Bounce 1.1.6 on Meitou 0.55.1. Its mesh classifier treats anonymous worn meshes as cloth and excludes overlays. Brutality labels generated layers as overlays and isolates the vertex and index arrays for each load.

**Observed** on Meitou 0.29.0. Brutality now appears under Melee in the Combat column in both Meitou and Faithful. The mod retains its XP curve and Faithful description.

Built against MeitouClient v0.37.0 (baff5f26b, .NET 11). Copy the whole `Brutality` folder into the configured Kenshi installationÃ¢â‚¬â„¢s `mods` folder. Enable `Brutality.mod` and trust its code in Meitou. Keep one Brutality build active per installation. The DLL loads through the stock code mod loader and uses the stock Meitou assemblies.

Open MeitouÃ¢â‚¬â„¢s mod settings to enable or disable Brutality and restart to apply. The in-game Brutality panel shows progression, unlocks and the current cleave chance. It also has switches for the HUD and Alt labels. Enable native Decapitation and Advanced Ragdolls for their corresponding effects. With developer tools enabled, use F10 **Brutality level (0-100)** or **Gore preview (selected)** to test the selected character.

The port includes directional head and limb cuts, rare paired arm or leg loss, head fragments and brains, chest or stomach cleaves, articulated torso fragments, attached intestines, race-coloured blood, stained weapons, and mechanical internals with sparks, smoke and scrap. Each torso half can be carried separately with the native animation. Living incapacitated enemies can be attacked at a selected body part. The punch-through controls govern new holes, including the damage threshold and hole size. A qualifying unarmed blow that destroys an organic head can scatter six head fragments and three brain fragments. The chance rises from 10% at Brutality 80 to 60% at 100.

Torso cleaves require a lethal sword or other blade slash to the chest or stomach with at least 70 delivered cut damage and at least 75% of that partÃ¢â‚¬â„¢s maximum health. With **Gore without progression**, lethal blade thrusts also qualify if delivered cut reaches both 70 and the full maximum HP of that part. The skill still trains, and effects use level 100. Brutality 100 gives qualifying hits a 95% chance. Four heavy head hits can open a localized wound. Jaw and skull variants require the major head tier and at least 35 force for the variant. Punch-through defaults to an unarmed chest or stomach hit with at least half the partÃ¢â‚¬â„¢s maximum health in delivered damage. Fatal flank blows can also open the torso. Fatal punches through a robot leave a metal opening. In the developer sandbox, use F10 **Force hits to** to pick the hit location and **Sandbox hero melee damage (1-12)** to make lethal hits easier to reproduce. The multiplier applies to the primary sandbox player.

Hard crushing blows to an arm or leg can break fingers or toes, shown as a bruise until the limb heals. Hard cuts can sever them: the digit is removed from the body mesh (and from gloves) and its stump is capped. Turn off **Severed fingers and toes** in the mod settings to stop new ones being cut; the debug Heal fully (restore limbs) gives them back.

Generated geometry is prepared in the background and admitted within bounded scene and renderer budgets. Simultaneous cuts can finish on different frames. At the mesh limit, settled uncarried halves can leave the scene temporarily. Their poses and shared loot are retained, and the halves can return when there is room. If a cut cannot be built, the native appearance is used. A targeted attack approaches and faces the selected body part when its ragdoll pose is available. The weapon can keep its stain when dropped and picked up. Torso halves retain earlier wounds and amputations. Torso halves, detached heads and severed limbs can be saved. Head pieces saved in flight resume their motion. Intestine poses retain their velocity, attachment and settled state. Burst debris is temporary. Nearby moving native ragdolls receive bounded normal impulses from fragment contacts through the stock physics update.

This port writes saves under `dxseba.brutality.stock`. It can import progression, wounds, cut shapes, weapon stain data and supported torso carries from earlier versions. Integrated aimed orders restore against a unique matching body part. Imported fragments rebuild on the saved map. Older DLL order sidecars and incompatible in-flight physics require a fresh order or pose.

## Build and package

Run the following commands from the repository root.

```powershell
dotnet build Brutality.Stock/Meitou.Brutality.Stock.csproj -c Release -p:MeitouClientPath=C:/path/to/MeitouClient
pwsh -File scripts/package-gore-mod.ps1 -OutputDirectory dist/Brutality -AssemblyPath Brutality.Stock/bin/Release/net11.0/Brutality.dll
```

The script creates `Brutality.mod` for discovery and includes the manifest, bundled anatomy, effects and licence notices. Install the resulting `dist/Brutality` folder. `Brutality` contains the shared source and assets. The engine is a separate MeitouClient checkout (see the repository README).

## Shared co-op (Meitou 0.46.2)

Install matching builds on the server and clients. Observed a remote body-part attack against a downed enemy and matching blood impact counts on two clients. In Free Clans, a PvP hit awarded XP visible in Stats after reconnect. The server sends cut geometry and seed data for torsos, limbs and heads. Remote physics uses terrain height and local rendering, so exact resting poses and indoor collisions can differ. Body-part targeting stays co-op only. Use `brutality-xp` to inspect the selected fighter and fragment counts.
