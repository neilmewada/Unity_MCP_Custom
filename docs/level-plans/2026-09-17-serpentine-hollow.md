# Serpentine Hollow — Tower Defence Level Build Spec

**Date:** 2026-09-17
**Scene:** `TowerDefenseSample` (the currently open scene; it contains only `Main Camera` and
`Directional Light`)
**Asset kit:** `Assets/Demo/Models` — grass variants only, snow variants unused
**Render pipeline:** URP 17.3

## Approved approach (rationale)

Single spawn on the west edge, one long serpentine of three east-west passes joined by two
U-turns, ending at a base compound in the south-east. The wood keep is the focal point; a
hill-and-tree plateau in the north-east balances the composition. The two U-turn pockets
(cells (9,7)-(9,8) and (2,4)-(2,5)) are the chokepoints — a tower there covers three path
segments. The strips between passes are premium buildable ground. Warm afternoon light, cool
fill, light fog.

## Coordinate convention

- 12x12 grid = 144 cells. `x` runs west→east (0..11), `z` runs south→north (0..11).
  One tile = one world unit. Tile centre at world `(x, 0, z)`.
- Local `+Z = N`, `+X = E` at rotation 0. Unity Y rotation is clockwise from above:
  N→E→S→W per +90°.
- Fill/path tile top surface is `y = 0.2` (tile bounds size y = 0.2, min y = 0). Anything
  standing on a tile (keep, hut, tower, prop) is placed at `y = 0.2`.
- Grid tiles (path, fill, full-tile decoration) only at rotY 0/90/180/270 and scale (1,1,1).
  Only small `detail-*` props get organic rotation/scale.

## Layout map

```
z
11  T  T  t  .  .  .  .  t  T  T  T  T
10  t  .  .  .  .  .  .  .  .  T  H  T
 9  A  -  -  -  -  -  -  -  ┐  .  .  t
 8  R  .  .  .  .  .  .  p  |  p  .  .
 7  .  .  .  p  p  p  p  p  |  p  R  .
 6  .  .  .  ┌──-──-──-──-──┘  .  .  .
 5  .  .  p  |  p  p  p  p  .  .  .  .
 4  T  .  p  |  p  .  .  .  .  .  .  .
 3  t  .  p  └──-──-──-──-──-──-──┐  .
 2  T  T  .  .  p  p  p  p  p  p  |  .
 1  t  T  .  .  .  .  .  .  C  K  X  W
 0  T  t  R  .  .  .  .  .  .  H  C  T
    0  1  2  3  4  5  6  7  8  9  10 11  x

A = spawn   X = base end tile   K = wood keep (on fill)   W = wood hut (on fill)
C = crystal tile   H = hill tile   R = rock tile   T = tree-quad/tree-double   t = tree
p = premium buildable (no props allowed)   . = plain buildable (fill; props/towers allowed)
```

Cell budget: 29 path + 28 full-tile decoration + 87 plain fill (`tile.fbx`) = 144.

## Hierarchy

Create these empty GameObjects at scene root (position 0,0,0), then parent everything under them:
`Path`, `Ground`, `Decoration`, `Base`, `Towers`, `Props`, `Lights`.
`Main Camera` and `Directional Light` stay at root. `Ground Backdrop` stays at root.

## 1. Path group (`Path`) — 29 tiles, `y = 0`, scale 1

Tile suffix = open edges at rotY 0. `tile-corner-square-N_W`: rot 0 → N,W; 90 → E,N;
180 → S,E; 270 → W,S. `tile-straight-N_S`: rot 0 → N,S; 90 → E,W.
`tile-spawn-end-N`: rot 90 → E. `tile-end-round-N`: rot 0 → N.

| # | Cell | Position | Asset (under `Assets/Demo/Models/`) | RotY | World opens |
|---|---|---|---|---|---|
| 1 | (0,9) | (0,0,9) | tile-spawn-end-N.fbx | 90 | E — **spawn** |
| 2 | (1,9) | (1,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 3 | (2,9) | (2,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 4 | (3,9) | (3,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 5 | (4,9) | (4,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 6 | (5,9) | (5,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 7 | (6,9) | (6,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 8 | (7,9) | (7,0,9) | tile-straight-N_S.fbx | 90 | E,W |
| 9 | (8,9) | (8,0,9) | tile-corner-square-N_W.fbx | 270 | W,S |
| 10 | (8,8) | (8,0,8) | tile-straight-N_S.fbx | 0 | N,S |
| 11 | (8,7) | (8,0,7) | tile-straight-N_S.fbx | 0 | N,S |
| 12 | (8,6) | (8,0,6) | tile-corner-square-N_W.fbx | 0 | N,W |
| 13 | (7,6) | (7,0,6) | tile-straight-N_S.fbx | 90 | E,W |
| 14 | (6,6) | (6,0,6) | tile-straight-N_S.fbx | 90 | E,W |
| 15 | (5,6) | (5,0,6) | tile-straight-N_S.fbx | 90 | E,W |
| 16 | (4,6) | (4,0,6) | tile-straight-N_S.fbx | 90 | E,W |
| 17 | (3,6) | (3,0,6) | tile-corner-square-N_W.fbx | 180 | S,E |
| 18 | (3,5) | (3,0,5) | tile-straight-N_S.fbx | 0 | N,S |
| 19 | (3,4) | (3,0,4) | tile-straight-N_S.fbx | 0 | N,S |
| 20 | (3,3) | (3,0,3) | tile-corner-square-N_W.fbx | 90 | E,N |
| 21 | (4,3) | (4,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 22 | (5,3) | (5,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 23 | (6,3) | (6,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 24 | (7,3) | (7,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 25 | (8,3) | (8,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 26 | (9,3) | (9,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 27 | (10,3) | (10,0,3) | tile-corner-square-N_W.fbx | 270 | W,S |
| 28 | (10,2) | (10,0,2) | tile-straight-N_S.fbx | 0 | N,S |
| 29 | (10,1) | (10,0,1) | tile-end-round-N.fbx | 0 | N — **base end** |

Route length 29 tiles. Validate with
`unity_validate_path(groupInstanceId=<Path id>, spawnNamePattern="spawn", exitNamePattern="tile-end-round")`.

## 2. Full-tile decoration (`Decoration`) — 28 tiles, `y = 0`, scale 1

These replace `tile.fbx` on their cell (each mesh includes its own ground tile).

| # | Cell | Position | Asset | RotY |
|---|---|---|---|---|
| 1 | (0,11) | (0,0,11) | tile-tree-quad.fbx | 0 |
| 2 | (1,11) | (1,0,11) | tile-tree-double.fbx | 90 |
| 3 | (2,11) | (2,0,11) | tile-tree.fbx | 180 |
| 4 | (7,11) | (7,0,11) | tile-tree.fbx | 90 |
| 5 | (8,11) | (8,0,11) | tile-tree-double.fbx | 270 |
| 6 | (9,11) | (9,0,11) | tile-tree-quad.fbx | 180 |
| 7 | (10,11) | (10,0,11) | tile-tree-quad.fbx | 90 |
| 8 | (11,11) | (11,0,11) | tile-tree-double.fbx | 0 |
| 9 | (0,10) | (0,0,10) | tile-tree.fbx | 270 |
| 10 | (9,10) | (9,0,10) | tile-tree-double.fbx | 180 |
| 11 | (10,10) | (10,0,10) | tile-hill.fbx | 0 |
| 12 | (11,10) | (11,0,10) | tile-tree-quad.fbx | 270 |
| 13 | (11,9) | (11,0,9) | tile-tree.fbx | 0 |
| 14 | (0,8) | (0,0,8) | tile-rock.fbx | 90 |
| 15 | (10,7) | (10,0,7) | tile-rock.fbx | 180 |
| 16 | (0,4) | (0,0,4) | tile-tree-quad.fbx | 90 |
| 17 | (0,3) | (0,0,3) | tile-tree.fbx | 180 |
| 18 | (0,2) | (0,0,2) | tile-tree-double.fbx | 0 |
| 19 | (1,2) | (1,0,2) | tile-tree-quad.fbx | 270 |
| 20 | (0,1) | (0,0,1) | tile-tree.fbx | 90 |
| 21 | (1,1) | (1,0,1) | tile-tree-double.fbx | 180 |
| 22 | (8,1) | (8,0,1) | tile-crystal.fbx | 0 |
| 23 | (0,0) | (0,0,0) | tile-tree-quad.fbx | 180 |
| 24 | (1,0) | (1,0,0) | tile-tree.fbx | 0 |
| 25 | (2,0) | (2,0,0) | tile-rock.fbx | 270 |
| 26 | (9,0) | (9,0,0) | tile-hill.fbx | 90 |
| 27 | (10,0) | (10,0,0) | tile-crystal.fbx | 180 |
| 28 | (11,0) | (11,0,0) | tile-tree-double.fbx | 90 |

## 3. Ground fill (`Ground`) — 87 × `tile.fbx`, `y = 0`, rotY 0, scale 1

One `tile.fbx` at `(x, 0, z)` for every cell below. Includes the cells under the keep, hut,
towers, and props.

| z | fill x values | count |
|---|---|---|
| 11 | 3,4,5,6 | 4 |
| 10 | 1,2,3,4,5,6,7,8 | 8 |
| 9 | 9,10 | 2 |
| 8 | 1,2,3,4,5,6,7,9,10,11 | 10 |
| 7 | 0,1,2,3,4,5,6,7,9,11 | 10 |
| 6 | 0,1,2,9,10,11 | 6 |
| 5 | 0,1,2,4,5,6,7,8,9,10,11 | 11 |
| 4 | 1,2,4,5,6,7,8,9,10,11 | 10 |
| 3 | 1,2,11 | 3 |
| 2 | 2,3,4,5,6,7,8,9,11 | 9 |
| 1 | 2,3,4,5,6,7,9,11 | 8 |
| 0 | 3,4,5,6,7,8 | 6 |
| | **total** | **87** |

Premium cells (fill, towers allowed, props not allowed):
(7,8), (9,8), (3,7), (4,7), (5,7), (6,7), (7,7), (9,7), (2,5), (4,5), (5,5), (6,5), (7,5),
(2,4), (4,4), (2,3), (4,2), (5,2), (6,2), (7,2), (8,2), (9,2).

## 4. Base group (`Base`)

Wood structures stand on fill tiles, so `y = 0.2`. Assumed front face is local +Z.

| Item | Cell | Position | Asset | RotY | Note |
|---|---|---|---|---|---|
| Keep | (9,1) | (9, 0.2, 1) | wood-structure-high.fbx | 90 | faces E onto the end tile |
| Hut | (11,1) | (11, 0.2, 1) | wood-structure.fbx | 270 | faces W onto the end tile |

End tile (10,1) stays clear of props.

## 5. Towers group (`Towers`) — 3 placement examples

Tower base at `y = 0.2` (on fill). Weapon `y = 0.2 + tower bounds.size.y`.
Heights: tower-round-build-d 1.79, tower-square-build-d 1.775, tower-round-build-b 1.0.

| # | Cell | Tower asset | Tower position | Tower rotY | Weapon asset | Weapon position | Weapon rotY | Covers |
|---|---|---|---|---|---|---|---|---|
| T1 | (9,7) | tower-round-build-d.fbx | (9, 0.2, 7) | 0 | weapon-ballista.fbx | (9, 1.99, 7) | 270 | pass 1 end, x=8 column, pass 2 — chokepoint 1 |
| T2 | (2,4) | tower-square-build-d.fbx | (2, 0.2, 4) | 0 | weapon-cannon.fbx | (2, 1.975, 4) | 90 | x=3 column, pass 2 start, pass 3 start — chokepoint 2 |
| T3 | (6,5) | tower-round-build-b.fbx | (6, 0.2, 5) | 0 | weapon-turret.fbx | (6, 1.2, 5) | 180 | pass 2 and pass 3 |

## 6. Props group (`Props`) — 15 small `detail-*` props, `y = 0.2`

All on plain fill cells (never path, decoration, premium, or the end tile). Scale is uniform
(s,s,s). Rotation is Y only.

| # | Cell | Asset | Position | RotY | Scale |
|---|---|---|---|---|---|
| Cluster A — rocks by the spawn ||||||
| 1 | (1,10) | detail-rocks-large.fbx | (1.3, 0.2, 10.0) | 12 | 1.0 |
| 2 | (2,10) | detail-rocks.fbx | (2.2, 0.2, 10.2) | 351 | 0.8 |
| 3 | (3,10) | detail-tree-large.fbx | (3.1, 0.2, 10.1) | 8 | 1.3 |
| Cluster B — west meadow ||||||
| 4 | (1,7) | detail-tree.fbx | (1.2, 0.2, 7.2) | 355 | 1.0 |
| 5 | (2,7) | detail-tree-large.fbx | (1.8, 0.2, 6.7) | 10 | 0.8 |
| 6 | (1,6) | detail-rocks.fbx | (0.9, 0.2, 6.2) | 14 | 1.3 |
| Cluster C — crystals under the north-east plateau ||||||
| 7 | (10,8) | detail-crystal.fbx | (10.2, 0.2, 8.3) | 6 | 1.3 |
| 8 | (11,8) | detail-crystal.fbx | (11.1, 0.2, 8.1) | 348 | 0.8 |
| 9 | (11,7) | detail-crystal-large.fbx | (11.15, 0.2, 7.1) | 12 | 1.0 |
| Cluster D — dirt and rocks on the south strip ||||||
| 10 | (5,1) | detail-dirt-large.fbx | (5.2, 0.2, 1.1) | 5 | 1.0 |
| 11 | (6,1) | detail-rocks.fbx | (6.1, 0.2, 1.1) | 350 | 1.3 |
| 12 | (6,0) | detail-dirt.fbx | (6.3, 0.2, 0.2) | 13 | 0.8 |
| Cluster E — trees on the east edge by the final turn ||||||
| 13 | (11,4) | detail-tree-large.fbx | (11.2, 0.2, 4.2) | 352 | 1.0 |
| 14 | (11,3) | detail-tree.fbx | (11.3, 0.2, 3.3) | 9 | 1.3 |
| 15 | (11,5) | detail-rocks.fbx | (10.8, 0.2, 4.9) | 355 | 0.8 |

## 7. Lighting (`Lights` group for the new lights; `Directional Light` stays at root)

| Object | Action | Values |
|---|---|---|
| Directional Light (existing, id 393914) | set transform + Light | rotation (50, 35, 0); color (1.0, 0.89, 0.72, 1); intensity 1.2; shadows Soft |
| Fill Light | new empty + `UnityEngine.Light` | position (0,0,0); rotation (30, 215, 0); type Directional; color (0.62, 0.72, 1.0, 1); intensity 0.35; shadows None |
| Base Light | new empty + `UnityEngine.Light` | position (10, 1.4, 1); type Point; color (1.0, 0.62, 0.3, 1); intensity 2.5; range 4.5 |
| Spawn Light | new empty + `UnityEngine.Light` | position (0, 1.2, 9); type Point; color (0.5, 0.7, 1.0, 1); intensity 1.6; range 3.5 |

Note: `unity_add_component` requires the fully qualified type name `UnityEngine.Light`.

## 8. Environment

`unity_set_environment`:
- ambientMode Trilight; sky (0.75, 0.84, 0.94, 1); equator (0.79, 0.72, 0.63, 1);
  ground (0.14, 0.20, 0.12, 1)
- fogEnabled true; fogMode Exponential; fogColor (0.56, 0.64, 0.55, 1); fogDensity 0.012

## 9. Backdrop and camera

| Object | Values |
|---|---|
| Ground Backdrop | `unity_create_gameobject` primitive Plane; position (5.5, -0.05, 5.5); rotation (0,0,0); scale (6, 1, 6) → 60x60 units; material `Assets/Materials/Backdrop_DarkGreen.mat` (existing) |
| Main Camera (existing, id 393906) | position (5.5, 11, -1.5); rotation (60, 0, 0). Centre ray lands at z ≈ 4.85. Take one game-view screenshot at the end; if the board is cut off, move the camera along z only, keep the pitch. |

## 10. Execution order

1. Environment (section 8), then lighting (section 7), backdrop (section 9).
2. Create the seven group objects.
3. Path tiles (section 1) → `unity_validate_path` must return `passed: true` before step 4.
4. Decoration tiles (2), fill tiles (3), base (4).
5. Towers (5), props (6).
6. Camera (9), one final game-view screenshot for the artistic check.
7. Ask the user to save the scene (Cmd+S) — the bridge has no save command.
