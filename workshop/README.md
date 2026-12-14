# Workshop ports for MeitouClient v0.28.1

**Verified** against the published source archives. [Inventory](inventory.csv) maps 97 DLL packages to their projects. [Workshop records](Workshop-published.csv) cover 98 item updates including two Build Mode Gizmo pages and the BERSERK data patch. CloakSlot is local only. See [change notes](Workshop-changes.md) and [verification](verification.md).

Build from the checkout root with .NET 11 and PowerShell.

```powershell
dotnet build Ports.slnx -c Release -p:Version=0.28.1 -p:BuildGitTag=v0.28.1
foreach ($project in Get-ChildItem workshop/projects/*/*/*.csproj) {
    dotnet build $project.FullName -c Release "-p:MeitouClientPath=$PWD" -p:Version=0.28.1 -p:BuildGitTag=v0.28.1
}
```

The 95 projects under `mods` use the client in this checkout. The three standalone projects retain their own licences. BERSERK requires the original Workshop item and game installation to generate the patch. See the individual READMEs for dependencies.
