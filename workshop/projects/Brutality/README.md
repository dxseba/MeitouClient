# Brutality

A gore code mod for [MeitouClient](https://github.com/VlcekM/MeitouClient), the open Kenshi engine. It ships as one DLL loaded by the
stock code mod loader; it does not change the engine. GPL-3.0-or-later, as MeitouClient.

- `Brutality.Stock/`: the stock-loader project that builds `Brutality.dll` (see its [README](Brutality.Stock/README.md) for features).
- `Brutality/`: shared sources and assets it compiles in.
- `scripts/package-gore-mod.ps1`: packages the DLL, manifest, anatomy and effects into an installable mod folder.

## Build

This repository holds the mod only. Clone MeitouClient (currently `7379edb60`, .NET 11) next to it, or point the build at a checkout:

```powershell
dotnet build Brutality.Stock/Meitou.Brutality.Stock.csproj -c Release -p:MeitouClientPath=C:/path/to/MeitouClient
pwsh -File scripts/package-gore-mod.ps1 -OutputDirectory dist/Brutality -AssemblyPath Brutality.Stock/bin/Release/net11.0/Brutality.dll
```

`MEITOU_CLIENT_PATH` works in place of the property. Copy `dist/Brutality` into Kenshi's `mods` folder, enable `Brutality.mod` and trust
its code in Meitou. Never commit original game files.
