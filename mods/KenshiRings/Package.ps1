param([Parameter(Mandatory)][string]$Original, [Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'bin/Release/net11.0'
if (Test-Path $Destination) { throw 'Select an empty, new staging path.' }
New-Item -ItemType Directory $Destination | Out-Null
foreach ($name in 'KenshiRingMod.mod','icons','gui','LICENSE.txt') {
    Copy-Item (Join-Path $Original $name) $Destination -Recurse
}
$layout = Join-Path $Destination 'gui/layout'
[xml]$xml = Get-Content (Join-Path $layout 'KenshiRing_InventoryCharacterWindow.layout') -Raw
foreach ($name in 'lbEIS_Eyes','lbNeck','lbGloves') {
    $label = $xml.SelectSingleNode("//Widget[@name='$name']")
    $null = $label.ParentNode.RemoveChild($label)
}
$eyes = $xml.SelectSingleNode("//Widget[@name='eyes_eyes']")
$hat = $xml.SelectSingleNode("//Widget[@name='eyes_hats']")
$eyes.position_real, $hat.position_real = $hat.position_real, $eyes.position_real
$xml.Save((Join-Path (Resolve-Path $layout) 'RingsShared.layout'))
Copy-Item (Join-Path $PSScriptRoot "../../LICENSE") (Join-Path $Destination "GPL-3.0.txt")
Copy-Item (Join-Path $bin 'KenshiRings.dll') $Destination
foreach ($file in 'README.md','meitou.json','CHANGELOG.txt') { Copy-Item (Join-Path $PSScriptRoot $file) $Destination }
$source = Get-ChildItem $PSScriptRoot -File | Where-Object Extension -In '.cs','.csproj','.json','.md','.txt','.ps1'
Compress-Archive -LiteralPath $source.FullName -DestinationPath (Join-Path $Destination 'source.zip')
