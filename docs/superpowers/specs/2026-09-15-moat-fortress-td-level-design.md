# Moat Fortress — Tower Defence Level Design

**Date:** 2026-09-15
**Scene:** `Assets/Scenes/Game.unity` (replaces the current 9x9 serpentine level)
**Asset kit:** `Assets/Demo/Models` (grass variants only; snow variants unused)

## Goal

A playable, readable tower-defence level with two enemy spawns that converge before a single
river crossing, then run to a base isolated behind the river. Two clear chokepoints, buildable
land on both sides of every interior path segment, a dead zone dressed as forest so it reads as
non-buildable, and a base that is the visual focal point.

"Playable" here means a layout a game can be built on: distinct spawn tiles, a distinct base tile,
a validator-confirmed connected path, and buildable ground with clear hot spots. No gameplay
scripts exist in the project and none are written as part of this design.

## Coordinate convention

- 12x12 grid. `x` runs west→east (0..11), `z` runs south→north (0..11). One tile = one world unit.
- Tile centre at integer coordinates `(x, 0, z)`. Every kit tile has a 1x1 footprint at unit scale.
- Local `+Z = N`, `+X = E` at rotation 0. Unity Y rotation is clockwise from above:
  N→E→S→W per +90°.
- Grid tiles (path, river, ground fill, full-tile decoration) are placed only at 0/90/180/270° and
  scale (1,1,1). Only small standalone `detail-*` props get organic rotation/scale variation.

## Layout map

```
z
11  T  T  t  .  .  R  B  T  ~  T  t  T
10  t  .  .  .  .  .  |  .  ~  T  H  C
 9  A  -  -  ┐  p  p  |  .  ~  C  K  W
 8  R  .  .  |  p  ┌──┘  .  ~  .  X  .
 7  .  .  .  └──-──Y  p  .  ~  p  |  .
 6  .  .  .  .  p  |  p  .  ~  p  |  .
 5  .  .  .  .  p  |  p  .  ~  p  |  .
 4  ~  ~  ~  ~  ~  =  ~  ~  ~  .  |  .
 3  .  .  .  .  .  |  p  p  p  p  |  .
 2  T  t  .  .  .  └──-──-──-──-──┘  .
 1  t  T  R  .  .  .  .  .  .  .  .  .
 0  T  t  T  H  .  .  .  .  .  .  .  .
    0  1  2  3  4  5  6  7  8  9  10 11  x

A = Spawn A   B = Spawn B   Y = 3-way merge   = = bridge   X = Base end tile
K = wood keep  W = wood hut  C = crystal tile  H = hill tile  R = rock tile
T = tree-quad / tree-double  t = tree (single)  ~ = river
p = premium buildable   . = plain buildable
```

## Path group (`Path`) — 34 tiles

Rotation column is Unity Y euler. "Opens" is the resulting world-space open edges.

| Cell | Asset | RotY | Opens | Role |
|---|---|---|---|---|
| (0,9) | tile-spawn-end-N | 90 | E | Spawn A |
| (1,9),(2,9) | tile-straight-N_S | 90 | E,W | |
| (3,9) | tile-corner-square-N_W | 270 | W,S | |
| (3,8) | tile-straight-N_S | 0 | N,S | |
| (3,7) | tile-corner-square-N_W | 90 | E,N | |
| (4,7) | tile-straight-N_S | 90 | E,W | |
| (5,7) | tile-split-3way-E_N_W | 270 | N,W,S | Merge |
| (6,11) | tile-spawn-end-round-N | 180 | S | Spawn B |
| (6,10),(6,9) | tile-straight-N_S | 0 | N,S | |
| (6,8) | tile-corner-square-N_W | 0 | N,W | |
| (5,8) | tile-corner-square-N_W | 180 | S,E | |
| (5,6),(5,5) | tile-straight-N_S | 0 | N,S | Chokepoint 1 |
| (5,4) | tile-river-bridge (renamed with confirmed suffix) | 0 or 90, per verification | N,S | Chokepoint 2 |
| (5,3) | tile-straight-N_S | 0 | N,S | |
| (5,2) | tile-corner-square-N_W | 90 | E,N | |
| (6,2)…(9,2) | tile-straight-N_S | 90 | E,W | |
| (10,2) | tile-corner-square-N_W | 270 | W,S | |
| (10,3)…(10,7) | tile-straight-N_S | 0 | N,S | East bank run |
| (10,8) | tile-end-round-N | 180 | S | Base |

Route length: 24 tiles from Spawn A, 22 from Spawn B.

## River group (`River`) — 15 tiles

| Cell | Asset | RotY |
|---|---|---|
| (0,4)…(4,4), (6,4), (7,4) | tile-river-straight (N-S at rot 0) | 90 |
| (8,4) | tile-river-corner-S_E | 180 (opens N,W) |
| (8,5)…(8,11) | tile-river-straight | 0 |

## Ground group (`Ground`)

- `tile.fbx` on every cell not occupied by path, river, or a decoration below (also under the base
  compound cells that hold props).
- Full-tile decoration (rot 0/90/180/270 only, scale 1):
  - South-west forest: (0,0) tree-quad, (1,0) tree, (2,0) tree-quad, (3,0) hill, (0,1) tree,
    (1,1) tree-quad, (2,1) rock, (0,2) tree-quad, (1,2) tree.
  - Spawn A frame: (0,8) rock, (0,10) tree, (0,11) tree-quad, (1,11) tree-double, (2,11) tree.
  - Spawn B frame: (5,11) rock, (7,11) tree-double.
  - Base compound: (9,9) crystal, (11,10) crystal, (10,10) hill, (9,10) tree-double, (9,11) tree,
    (10,11) tree-double, (11,11) tree-quad.
- Vary decoration rotation among the four 90° steps so identical tiles don't repeat.

## Base group (`Base`)

- (10,9) wood-structure-high (the keep), rotY 180 so it faces the end tile.
- (11,9) wood-structure (hut).
- Point light "Base Light" at (10, 1.5, 8.5): warm orange, range 4, intensity ~2.
- End tile (10,8) stays clear.

## Props group (`Props`)

Small standalone `detail-*` props only. Clusters of 3 on plain tiles, never on premium tiles,
never on path/river. Rotation ±5–15° off any base, scale from {0.8, 1.0, 1.3}, no two adjacent
props at the same scale. Suggested clusters:
- detail-rocks ×3 around (2,3), (3,3), (4,1).
- detail-tree ×3 around (1,10), (2,10), (1,3).
- detail-crystal ×3 around (11,3), (11,5), (11,7) (east edge, hints at the base's crystals).
- detail-rocks-large ×1 at (7,10), detail-dirt ×2 at (8,0), (11,0).

## Towers group (`Towers`) — three placement examples

Stacked from `y = 0`; weapon at `y = tower.bounds.max.y`.

| Cell | Tower | Weapon | Shows |
|---|---|---|---|
| (4,8) | tower-round-build-d | weapon-ballista | Fork pocket, hits both branches |
| (9,3) | tower-square-build-d | weapon-cannon | South bank, covers bridge + corridor + north turn |
| (9,6) | tower-round-build-b | weapon-turret | East bank strip, last approach |

## Lighting and environment

- Directional key light: warm (approx. #FFE3B8), intensity 1.2, rotation (50, -35, 0) — low
  afternoon sun from the south-west.
- Fill light (existing "Fill Light"): cool (approx. #9FB8FF), intensity 0.35, from the north-east.
- Remove "Tower Highlight". Add "Base Light" (see Base group).
- Environment: Trilight ambient — sky #BFD6F0, equator #C9B8A0, ground #24331E. Exponential fog,
  colour #8FA38C, density ~0.012.
- "Ground Backdrop": scale to cover roughly 60x60 centred on (5.5, 0, 5.5), y slightly below 0,
  colour dark desaturated green.
- Main Camera: position (5.5, 11, -3.5), rotation (55, 0, 0) — adjust after a game-view
  screenshot so the full 12x12 board fits with the base in the upper right.

## Hierarchy

```
Main Camera
Directional Light
Fill Light
Ground Backdrop
-- Path --
-- River --
-- Ground --
-- Base --      (keep, hut, Base Light)
-- Props --
-- Towers --
```

## Verification plan

1. **Orientation check before building.** Instantiate `tile-river-bridge`, `tile-split-3way-E_N_W`,
   `tile-river-corner-S_E`, `tile-end-round-N`, `tile-spawn-end-round-N` at rot 0 in a row at
   z = 20, screenshot top-down, confirm each suffix and determine the bridge's path axis. Delete them.
2. **Rename the bridge asset** (`.fbx` + `.meta` together, via `git mv`) to
   `tile-river-bridge-N_S.fbx` or `-E_W` according to step 1, so the validator treats it as a
   path tile. Update the Path table rotation to match.
3. **Clear the old level:** destroy `-- Path Tiles 9x9 --`, `-- Ground --`, `-- Towers --`,
   `-- Props --`, `Tower Highlight`.
4. **Build** groups in order: River, Path, Ground, Base, Props, Towers, lighting, camera.
5. **Validate path:** `unity_validate_path(groupInstanceId=<Path>, spawnNamePattern="spawn",
   exitNamePattern="tile-end-round")` must return `passed: true`. The exit pattern is
   `tile-end-round` (not `end-round`) so `tile-spawn-end-round-N` is not misclassified as an exit.
6. **Hygiene validate** River and Ground groups (rotation/scale only).
7. **Screenshots:** one scene view, one game view, for the artistic check.

## Out of scope

- Gameplay scripts (enemy movement, tower placement, waves).
- Snow variant of the level.
- Elevation via slope tiles.
