# Cloak Slot

A MeitouClient code mod that adds a **cloak** equipment slot. You wear a cloak there over your body armour, and you get its stats and see its mesh.

## What counts as a cloak

Vanilla Kenshi has no cloak slot and no cloak item type. Its long garments (Dustcoat, Longcoat, Monk Robe, dusters) are body armour: an `ARMOUR`
with `slot` Body, worn in the `armour` section. The mod treats a body-slot `ARMOUR` as a cloak when its name contains *cloak, cape, poncho, mantle,
coat, robe, duster, shawl* or *cowl*. This also covers mods' cloaks. **Observed** (2026-11-19, vanilla data plus the local load order): 61 records match.

## How it hooks Meitou (Harmony, API version 1)

| Hook | Effect |
|---|---|
| `InventoryCommands.IsEquipmentSection` (postfix) | `cloak` is worn gear: armour stats (`CharacterAssembly`), saves, stealing and loot rules follow it |
| `InventoryCommands.SectionSize` (postfix) | 4 × 6 cells, the body slot's size |
| `InventoryCommands.SlotRefusal` (postfix) and `PlayerSystem.Place` (prefix) | a drag drop takes only a cloak |
| `InventoryCommands.Transfer` (prefix) | a loot-window move into `cloak` follows the clothing-slot rules |
| `InventoryCommands.TryEquip` (postfix) | a right click wears a cloak in `cloak` when the body slot is taken |
| `SavedKit.Worn` (one added entry) | the cloak's mesh is drawn on the character |
| `PlayerInterface` `ArrangeEquipmentGrid`, `SectionsOf`, `Spot`, `AddItemCell` | the slot (labelled CLOAK) in the right column between the data panel and the INVENTORY title, as a drop target, with the icon scaled to fit |

A save keeps the item's section name, so a worn cloak survives saving and loading in Meitou. The original game would not know the `cloak` section;
what it does with such an item is **Unknown**.

## Build and install

Clone MeitouClient next to this repository, or pass `-p:MeitouClientPath=...`, or set `MEITOU_CLIENT_PATH`.

```powershell
./scripts/deploy.ps1
```

This builds the mod, writes an empty `CloakSlot.mod` and copies the mod into `<Kenshi>/mods/CloakSlot`. Kenshi is found from `-KenshiPath`, then
`KENSHI_PATH`, then Steam's default folder. Then enable it in the launcher and allow its code.

## Status

- **Verified** (`meitou-tools mod-check`, autosave, 120 ticks): the mod loads, every simulation patch applies, and the state hash agrees run to run
  and between 1 and 4 threads.
- **Verified** (scratch harness against `MeitouClient.dll`): all five interface patches bind.
- **Observed** (2026-11-19, autosave0, 1600x900, a scratch mod putting a Dustcoat in the slot over Orange Gusoku Armour): the slot and its label draw,
  the icon shows, defence rose 1006 to 1011 and dodge 216 to 237. At that size the free band holds one row, so the icon is small.
- **Unknown**: the cloak mesh on the character (not looked at), dragging in and out by hand.

GPL-3.0-or-later.
