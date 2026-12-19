# Workshop ports for MeitouClient v0.37.0

[Compatibility and feedback](feedback-0.37.0.md) covers the build against baff5f26b. The [release manifest](release-0.37.0.csv) lists 98 Workshop items with source and changelog hashes. CloakSlot remains local.

Build from the checkout root with .NET 11 and PowerShell.

```powershell
dotnet build Ports.slnx -c Release -p:Version=0.37.0 -p:BuildGitTag=v0.37.0
foreach ($project in Get-ChildItem workshop/projects/*/*/*.csproj) {
    dotnet build $project.FullName -c Release "-p:MeitouClientPath=$PWD" -p:Version=0.37.0 -p:BuildGitTag=v0.37.0
}
```

The 96 projects under `mods` use the client in this checkout. The three standalone projects retain their own licences. BERSERK requires the original Workshop item and game installation to generate the patch. See the individual READMEs for dependencies.


## 0.29.0 archive

[0.29.0 release manifest](release-0.29.0.csv) links 98 existing Workshop pages to their projects, package checksums and change notes. CloakSlot remains local. **Verified** against the staged archives. All 1,356 archived project files match the 0.29.0 release checkout, excluding generated BUILD.txt instructions.

**Verified** on v0.29.0 (541e0e69a). Release builds produced 98 code packages and the BERSERK generator. An isolated 1280x720 launch loaded 96 code mods, the BERSERK patch and 13 original data mods (110 entries) without skipped key bindings. Use DirectControl instead of ActionRpg and DesolationSystem instead of AttackSpeedUncapped. Keep required original Workshop items installed.

**Observed** with original Quests & Contracts data: the ledger initialized 78 variables and 2707 signals. **Unknown**: full quest progression and interactions across other load orders.

**Verified** with mod-check on autosave0. Two groups of 95 and 2 code mods agreed for 600 ticks across repeated runs and one versus four threads. [Kenshi Rings](../mods/KenshiRings/README.md) was checked manually. The full client suite passed 513 tests and skipped 8. The same three failures (map feature count, base textures and Hub path points) reproduced on an unmodified v0.29.0 tree with the same installation.

## 0.28.1 archive

[Inventory](inventory.csv), [Workshop records](Workshop-published.csv), [change notes](Workshop-changes.md) and [verification](verification.md) describe the earlier release.
