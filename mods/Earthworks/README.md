# Earthworks

Port of *Earthworks* (Workshop 3829117994), from its GPL-3 `source/` folder, Lua scripts, README, Workshop text and `Earthworks.mod`. The
original is a required item: its `Earthworks.mod` (loaded as data with the original enabled) brings the three Earthworks buildings and the
research that unlocks them. Its TerrainLab DLLs and KenshiLua scripts are never run.

- **Leveling:** placing it levels a rectangle at once: a flat floor with a 7.2 m bank to the ground round it, cut and fill. Its height is the
  ground's at the centre; the panel raises or lowers it by 1.8 m, matches a floor beside it, or sets it back to automatic.
- **Passage:** placing it cuts a straight road along the building's facing at once: from the ground's height at one end to the other's, level
  across, with 7.2 m banks at the sides and 3.6 m at the ends. Steeper than 35° it is refused and changes nothing.
- **Undo and lasting:** losing a Leveling or Passage before it is complete (cancel, dismantle) brings the ground back; once complete its ground
  stays, even if the building is dismantled later. A new size or height shapes the project again from the ground as it is then.
- **Clearing:** a Clearing building clears the scenery in its area as engineers build it, over 16 steps of the construction progress, by area;
  dismantling it brings the scenery back. A shaped Leveling or Passage clears its whole area at once, for as long as its ground does.
  - Trees, rocks and other scenery marked `avoid towns` go from the drawn foliage and the navmesh. Resource rocks (iron, copper) stay.
  - A building inside a town's own no-foliage range clears nothing, so it can never shrink the town's cleared area.
- **Area:** a rectangle turned with the building (rotate it while placing). Its size defaults to the settings' width and depth (28.8 m); the
  panel changes it in 7.2 m steps (a Passage's length in 57.6 m steps past 115.2 m) within the original's limits, until it is complete.
- **Saved per save:** the engine keeps the ground (terrain patches); the mod's sidecar and state hash keep sizes, chosen heights and which
  projects are complete.
- **Shovel:** a character whose build task works an Earthworks site holds the original's `TerrainLabShovel7.mesh` on its right hand.
- **Settings:** Shape the ground, Clear scenery, Default width, Default depth, Shovel.

## Facts

- **Verified** (`scripts/modules/native_earthworks.lua`, `ids` table): `880010-TerrainLab.mod` is Leveling (`platform`), `880011` Passage
  (`pass`), `880012` Clearing (`clearance`). `Earthworks.mod` lists all three under `enable buildings` of the starts' research
  (`5359-gamedata.base`, `46044-rebirth.mod`). Their data names are Russian; the scripts' localisation table gives Clearing, Leveling, Passage.
- **Verified** (original source, read as text):
  - Limits (`surface_projects.inc:116`, `earthworks_limits.h:4`): a floor 144–1152 units a side; a road 72–1152 wide, 144–9216 long; 256
    projects a save.
  - The ground changes when a project is confirmed, not with construction (`native_earthworks.lua:259`, `ApplyTrackedPlan`); completing it
    destroys the marker building and keeps the ground (`:280`); losing the building before that rolls the ground back (`:321`, `:333`).
    Cancelling an older project leaves samples a later project owns at the later value (`terrain_undo.h`).
  - Heights are worked out on every second heightmap sample (36 units) of a window whose corners lie on that grid (`surface_projects.inc:155`);
    a sample between two grid points is their mean along the row or column, between four the mean of the (i, j)–(i+1, j+1) diagonal (`:190`).
    Rounding is half away from zero.
  - Floor: height = the ground's at the centre unless chosen, rounded to a raw step (`:133`, `:135`). Weight `1 - smoothstep(d / 72)` with `d`
    the distance outside the rectangle in its own axes (`:173`); a grid point whose 72-unit square of cells overlaps the rectangle takes the
    floor height outright (`:174`, `quad_shape.h` `quad_node_supports_floor`). Outside its rectangle, a point on another floor keeps its
    height (`:181`). It owns the samples within 72 units of its rectangle, not another floor's outside its own (`:214`).
  - Road: centre snapped to the 36-unit grid (`:120`); ends' heights at ± half the length (`:130`), refused above a grade of tan 35°
    (`:146`, `road_surface.h:11`); the road rises linearly between them and is level beyond; weight = side bank over 72 × end bank over 36
    (`road_surface.h:17`). It owns |along| < length/2 + 36 and |across| < width/2 + 72 (`:214`).
  - A cut or fill over 180 units warns (`native_earthworks.lua:204`). The height detent snaps a dragged floor to a floor within 72 units
    when within 6 units of its height (`earthwork_height_snap.lua:31`, `:53`).
  - A Leveling and a Passage clear at once (`native_earthworks.lua:259`): a floor's rectangle grown by 144 a side (`clearance_regions.inc:57`),
    a road's owned area tested at the four 36-unit grid points round each point (`:102`).
- **Verified** (docs/formats/foliage.md "Towns", `FoliageWorld.NearestTown`): an owned outpost's circle rejects `avoid towns` meshes but not
  resource rocks, and the nearest town decides. The port covers a rectangle with circles on a grid (spacing at most 144, each reaching its
  cell's corners), overshooting the edge by at most about a fifth of a cell.
- **Observed** (0.26.3-nightly.20261204, new game, a slope at -48979, 4932; heights read from the drawn terrain):
  - A 28.8 m Leveling went flat at 1595.72 across ±144 at once, its bank meeting the slope by ±252; dismantling the unfinished site brought
    the slope back. Built with Building Material and then dismantled, its floor stayed and the builder stood on it at 1595.7.
  - A Passage along +Z rose 12.2 units per 7.2 m, level across; turned 90° up a slope of grade 1.45 it was refused and the ground stayed.
  - Saved and loaded, an unfinished Leveling kept its floor; a Passage placed after the save was gone with its ground.
  - The panel widened a floor to 36 m, raised it by 1.8 m to 1700.10, and a second Leveling 30 m beside took that height with Match floor;
    the two floors joined flat.
- **Unknown**: the shovel's grip offset on `Bip01 R Hand` (hung at the bone's origin); whether the port's Passage clearing (its owned area
  grown by 72 across and 36 at each end) matches the original's grid test on a turned road.

## Harmony

- `Meitou.Game.Host.WorldSync.BuildingSync.UpdateFoliageTowns` (prefix): works out the clearings from the snapshot's buildings and the patches
  in force. When they changed, it clears the sync's private `_foliageOutposts` so the towns are given again.
- `Meitou.Simulation.Navigation.NavSystem.SetPlayerTowns` (prefix): appends the clearings, as owned outposts, to the outposts given. The
  navmesh rebuilds the zones they touch, and the foliage renderer takes the same list.

## Port choices

- A project is the building's own place and rotation (Meitou's build mode), resized and its height set from its panel, not drawn with the
  original's two corners, drag handles, `<` `>` rotation and XYZ gizmo. Match floor stands in for the gizmo's height detent.
- A Passage runs along the building's facing; the original's runs along the drawn line (or downhill).
- A completed Leveling or Passage keeps its building (the original destroys it); dismantling it later keeps the ground but brings the scenery
  back.
- Each project is one terrain patch (`context.Terrain`, Meitou 0.26.1's API) whose id holds its site, size, height and rectangle, so the
  patches in force, kept by the engine with the save, are the project list.

## Not ported yet

- The two-corner drawing, outline, drag handles and gizmo: the mod API has no ground point under the pointer or drawn world outlines.
- The digging cycle `TLShovelDig10M/F.skeleton`: a clip from a loose Ogre skeleton has no way into a race's clip set without a new loader.
- The original's notice when a floor cuts an earlier passage, and its check that a site has a walkable way in.
- Reading a save made with the original (`TerrainLab.state`: heights, clearing mask, project rows).
