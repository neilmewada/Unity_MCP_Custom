# Twin Bridges — Tower Defence Level Build Spec

**Date:** 2026-10-02
**Scene:** `TowerDefenseSample` (the currently open scene; it contains only `Main Camera` and
`Directional Light` at root)
**Asset kit:** `Assets/Demo/Models` — grass variants only, snow variants unused
**Render pipeline:** URP

## Approved approach (rationale)

Approach A "Twin Bridges". A river runs south→north at x=8, with a one-cell jog to the east at
the top so it leaves the map at x=9. One spawn on the north edge at (2,11). The enemy path
runs south, turns east along z=8, crosses the river on **bridge 1** at (8,8), drops down the
east bank along x=11, comes back west along z=3 over **bridge 2** at (8,3), then turns north
up x=4 to the exit tile at (4,5) with the wood keep behind it at (4,6).

The loop encloses a courtyard (x=5..7 and x=9..10, z=4..7) split by the river: towers there
cover both bridges and both horizontal passes, so it is the premium zone. The two bridges are
the chokepoints. A crystal tile at (6,6) occupies one courtyard cell so the courtyard isn't a
blank block. Focal points: the river itself (with a crystal cluster at the jog), and the keep
compound in the west-centre. Warm afternoon key light, cool fill, light fog.

## Coordinate convention

- 14x12 grid = 168 cells. `x` runs west→east (0..13), `z` runs south→north (0..11).
  One tile = one world unit. Tile centre at world `(x, 0, z)`.
- Local `+Z = N`, `+X = E` at rotation 0. Unity Y rotation is clockwise from above:
  N→E→S→W per +90°.
- Fill/path tile top surface is `y = 0.2` (`tile.fbx` bounds size y = 0.2, min y = 0).
  Anything standing on a tile (keep, hut, tower, prop) is placed at `y = 0.2`.
- Grid tiles (path, river, fill, full-tile decoration) only at rotY 0/90/180/270 and scale
  (1,1,1). Only small `detail-*` props get organic rotation/scale.

## Tile rules used in this spec

Suffix = open edges at rotY 0. Rotating by +90° maps N→E, E→S, S→W, W→N.

| Asset | rot 0 | rot 90 | rot 180 | rot 270 |
|---|---|---|---|---|
| tile-straight-N_S | N,S | E,W | S,N | W,E |
| tile-corner-square-N_W | N,W | E,N | S,E | W,S |
| tile-spawn-end-round-N | N | E | S | W |
| tile-end-round-N | N | E | S | W |
| tile-river-bridge-E_W (walkable deck) | E,W | N,S | — | — |
| tile-river-bridge-E_W (water axis, not a path edge) | N,S | E,W | — | — |
| tile-river-straight (no suffix; water N,S at rot 0) | N,S | E,W | — | — |
| tile-river-corner-N_W (water edges) | N,W | E,N | S,E | W,S |

## Layout map

```
z
11  T  C  A  t  .  .  .  T  .  ~  .  T  T  T
10  t  .  |  .  .  .  .  .  ~  ~  .  t  H  T
 9  .  .  |  .  .  .  .  R  ~  .  .  .  .  t
 8  T  .  ┌──-──-──-──-──B──-──-──┐  .  .
 7  t  .  .  .  .  p  p  p  ~  p  p  |  .  R
 6  .  .  .  h  K  p  C  p  ~  p  p  |  .  .
 5  .  .  .  .  X  p  p  p  ~  p  p  |  .  T
 4  T  .  .  .  |  p  p  p  ~  p  p  |  .  t
 3  t  .  .  .  └──-──-──-──B──-──-──┘  .  .
 2  T  T  .  .  .  .  .  .  ~  .  .  .  H  T
 1  t  .  .  .  C  .  .  .  ~  .  R  .  .  t
 0  T  t  .  .  .  .  .  .  ~  .  .  T  T  T
    0  1  2  3  4  5  6  7  8  9  10 11 12 13  x

A = spawn (north edge)   X = exit end tile   B = bridge (path over river)   ~ = river
K = wood keep (on fill)  h = wood hut (on fill)
C = crystal tile   H = hill tile   R = rock tile   T = tree-quad/tree-double   t = tree
p = premium buildable (fill; towers allowed, props not allowed)
. = plain buildable (fill; props/towers allowed)
```

Cell budget: 27 path + 11 river + 34 full-tile decoration + 96 plain fill (`tile.fbx`) = 168.

## Hierarchy

Create these empty GameObjects at scene root (position 0,0,0), then parent everything under
them: `Path`, `River`, `Ground`, `Decoration`, `Base`, `Towers`, `Props`, `Lights`.
`Main Camera`, `Directional Light`, and `Ground Backdrop` stay at root.

## 1. Path group (`Path`) — 27 tiles, `y = 0`, scale 1

| # | Cell | Position | Asset (under `Assets/Demo/Models/`) | RotY | World opens |
|---|---|---|---|---|---|
| 1 | (2,11) | (2,0,11) | tile-spawn-end-round-N.fbx | 180 | S — **spawn** |
| 2 | (2,10) | (2,0,10) | tile-straight-N_S.fbx | 0 | N,S |
| 3 | (2,9) | (2,0,9) | tile-straight-N_S.fbx | 0 | N,S |
| 4 | (2,8) | (2,0,8) | tile-corner-square-N_W.fbx | 90 | E,N |
| 5 | (3,8) | (3,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 6 | (4,8) | (4,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 7 | (5,8) | (5,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 8 | (6,8) | (6,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 9 | (7,8) | (7,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 10 | (8,8) | (8,0,8) | tile-river-bridge-E_W.fbx | 0 | E,W — **bridge 1** (water N,S) |
| 11 | (9,8) | (9,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 12 | (10,8) | (10,0,8) | tile-straight-N_S.fbx | 90 | E,W |
| 13 | (11,8) | (11,0,8) | tile-corner-square-N_W.fbx | 270 | W,S |
| 14 | (11,7) | (11,0,7) | tile-straight-N_S.fbx | 0 | N,S |
| 15 | (11,6) | (11,0,6) | tile-straight-N_S.fbx | 0 | N,S |
| 16 | (11,5) | (11,0,5) | tile-straight-N_S.fbx | 0 | N,S |
| 17 | (11,4) | (11,0,4) | tile-straight-N_S.fbx | 0 | N,S |
| 18 | (11,3) | (11,0,3) | tile-corner-square-N_W.fbx | 0 | N,W |
| 19 | (10,3) | (10,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 20 | (9,3) | (9,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 21 | (8,3) | (8,0,3) | tile-river-bridge-E_W.fbx | 0 | E,W — **bridge 2** (water N,S) |
| 22 | (7,3) | (7,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 23 | (6,3) | (6,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 24 | (5,3) | (5,0,3) | tile-straight-N_S.fbx | 90 | E,W |
| 25 | (4,3) | (4,0,3) | tile-corner-square-N_W.fbx | 90 | E,N |
| 26 | (4,4) | (4,0,4) | tile-straight-N_S.fbx | 0 | N,S |
| 27 | (4,5) | (4,0,5) | tile-end-round-N.fbx | 180 | S — **exit** |

Route length 27 tiles. Validate with
`unity_validate_path(groupInstanceId=<Path id>, spawnNamePattern="spawn", exitNamePattern="tile-end-round")`.
(`exitNamePattern` must be `tile-end-round`, not `end-round`, because
`tile-spawn-end-round-N` contains `end-round`.)

## 2. River group (`River`) — 11 tiles, `y = 0`, scale 1

Water continuity (manual check — the validator cannot do this one because
`tile-river-straight` has no suffix and the bridges declare only their deck edges):

| # | Cell | Position | Asset | RotY | Water edges | Faces |
|---|---|---|---|---|---|---|
| 1 | (8,0) | (8,0,0) | tile-river-straight.fbx | 0 | N,S | S: map edge; N: river (8,1) |
| 2 | (8,1) | (8,0,1) | tile-river-straight.fbx | 0 | N,S | river (8,0), river (8,2) |
| 3 | (8,2) | (8,0,2) | tile-river-straight.fbx | 0 | N,S | river (8,1), bridge 2 (8,3) water N,S |
| 4 | (8,4) | (8,0,4) | tile-river-straight.fbx | 0 | N,S | bridge 2 (8,3), river (8,5) |
| 5 | (8,5) | (8,0,5) | tile-river-straight.fbx | 0 | N,S | river (8,4), river (8,6) |
| 6 | (8,6) | (8,0,6) | tile-river-straight.fbx | 0 | N,S | river (8,5), river (8,7) |
| 7 | (8,7) | (8,0,7) | tile-river-straight.fbx | 0 | N,S | river (8,6), bridge 1 (8,8) water N,S |
| 8 | (8,9) | (8,0,9) | tile-river-straight.fbx | 0 | N,S | bridge 1 (8,8), corner (8,10) |
| 9 | (8,10) | (8,0,10) | tile-river-corner-N_W.fbx | 180 | S,E | S: river (8,9); E: corner (9,10) |
| 10 | (9,10) | (9,0,10) | tile-river-corner-N_W.fbx | 0 | N,W | W: corner (8,10); N: river (9,11) |
| 11 | (9,11) | (9,0,11) | tile-river-straight.fbx | 0 | N,S | S: corner (9,10); N: map edge |

Validator note for this group: running `unity_validate_path` on `River` is still worthwhile
for the rotation/scale sweep, but it **will** report edge-mismatch failures on the two
`tile-river-corner-N_W` tiles (their suffix is parsed as path edges and their neighbours are
unsuffixed). Those two edge failures are expected noise; only rotation/scale failures count.

## 3. Full-tile decoration (`Decoration`) — 34 tiles, `y = 0`, scale 1

These replace `tile.fbx` on their cell (each mesh includes its own ground tile).

| # | Cell | Position | Asset | RotY |
|---|---|---|---|---|
| 1 | (0,11) | (0,0,11) | tile-tree-quad.fbx | 0 |
| 2 | (1,11) | (1,0,11) | tile-crystal.fbx | 90 |
| 3 | (3,11) | (3,0,11) | tile-tree.fbx | 180 |
| 4 | (7,11) | (7,0,11) | tile-tree-quad.fbx | 270 |
| 5 | (11,11) | (11,0,11) | tile-tree-double.fbx | 90 |
| 6 | (12,11) | (12,0,11) | tile-tree-quad.fbx | 180 |
| 7 | (13,11) | (13,0,11) | tile-tree-double.fbx | 0 |
| 8 | (0,10) | (0,0,10) | tile-tree.fbx | 270 |
| 9 | (11,10) | (11,0,10) | tile-tree.fbx | 0 |
| 10 | (12,10) | (12,0,10) | tile-hill.fbx | 90 |
| 11 | (13,10) | (13,0,10) | tile-tree-quad.fbx | 270 |
| 12 | (7,9) | (7,0,9) | tile-rock.fbx | 180 |
| 13 | (13,9) | (13,0,9) | tile-tree.fbx | 90 |
| 14 | (0,8) | (0,0,8) | tile-tree-quad.fbx | 90 |
| 15 | (0,7) | (0,0,7) | tile-tree.fbx | 0 |
| 16 | (13,7) | (13,0,7) | tile-rock.fbx | 270 |
| 17 | (6,6) | (6,0,6) | tile-crystal.fbx | 0 |
| 18 | (13,5) | (13,0,5) | tile-tree-quad.fbx | 180 |
| 19 | (0,4) | (0,0,4) | tile-tree-double.fbx | 270 |
| 20 | (13,4) | (13,0,4) | tile-tree.fbx | 180 |
| 21 | (0,3) | (0,0,3) | tile-tree.fbx | 90 |
| 22 | (0,2) | (0,0,2) | tile-tree-quad.fbx | 180 |
| 23 | (1,2) | (1,0,2) | tile-tree-double.fbx | 0 |
| 24 | (12,2) | (12,0,2) | tile-hill.fbx | 270 |
| 25 | (13,2) | (13,0,2) | tile-tree-quad.fbx | 0 |
| 26 | (0,1) | (0,0,1) | tile-tree.fbx | 270 |
| 27 | (4,1) | (4,0,1) | tile-crystal.fbx | 180 |
| 28 | (10,1) | (10,0,1) | tile-rock.fbx | 0 |
| 29 | (13,1) | (13,0,1) | tile-tree.fbx | 0 |
| 30 | (0,0) | (0,0,0) | tile-tree-quad.fbx | 270 |
| 31 | (1,0) | (1,0,0) | tile-tree.fbx | 180 |
| 32 | (11,0) | (11,0,0) | tile-tree-double.fbx | 90 |
| 33 | (12,0) | (12,0,0) | tile-tree-quad.fbx | 0 |
| 34 | (13,0) | (13,0,0) | tile-tree-double.fbx | 180 |

## 4. Ground fill (`Ground`) — 96 × `tile.fbx`, `y = 0`, rotY 0, scale 1

One `tile.fbx` at `(x, 0, z)` for every cell below. Includes the cells under the keep, hut,
towers, and props.

| z | fill x values | count |
|---|---|---|
| 11 | 4,5,6,8,10 | 5 |
| 10 | 1,3,4,5,6,7,10 | 7 |
| 9 | 0,1,3,4,5,6,9,10,11,12 | 10 |
| 8 | 1,12,13 | 3 |
| 7 | 1,2,3,4,5,6,7,9,10,12 | 10 |
| 6 | 0,1,2,3,4,5,7,9,10,12,13 | 11 |
| 5 | 0,1,2,3,5,6,7,9,10,12 | 10 |
| 4 | 1,2,3,5,6,7,9,10,12 | 9 |
| 3 | 1,2,3,12,13 | 5 |
| 2 | 2,3,4,5,6,7,9,10,11 | 9 |
| 1 | 1,2,3,5,6,7,9,11,12 | 9 |
| 0 | 2,3,4,5,6,7,9,10 | 8 |
| | **total** | **96** |

Premium cells (fill, towers allowed, props not allowed) — 19:
(5,4), (5,5), (5,6), (5,7), (6,4), (6,5), (6,7), (7,4), (7,5), (7,6), (7,7),
(9,4), (9,5), (9,6), (9,7), (10,4), (10,5), (10,6), (10,7).

## 5. Base group (`Base`)

Wood structures stand on fill tiles, so `y = 0.2`. Assumed front face is local +Z.

| Item | Cell | Position | Asset | RotY | Note |
|---|---|---|---|---|---|
| Keep | (4,6) | (4, 0.2, 6) | wood-structure-high.fbx | 180 | faces S onto the exit tile (4,5) |
| Hut | (3,6) | (3, 0.2, 6) | wood-structure.fbx | 90 | faces E toward the keep |

Exit tile (4,5) stays clear of props.

## 6. Towers group (`Towers`) — 4 placement examples

Tower base at `y = 0.2` (on fill). Each stacked piece sits at the top of the piece below;
weapon `y = 0.2 + total tower height`. Piece heights (bounds size y):
tower-square-build-a 1.0; tower-round-build-b 1.0; tower-square-bottom-a 0.5,
tower-square-middle-a 0.5, tower-square-top-a 0.5; tower-round-bottom-a 0.6,
tower-round-top-b 0.5.

| # | Cell | Piece | Asset | Position | RotY | Covers |
|---|---|---|---|---|---|---|
| T1 | (7,7) | tower | tower-square-build-a.fbx | (7, 0.2, 7) | 0 | bridge 1, z=8 pass (x=3..10), west bank — **chokepoint 1** |
| T1 | (7,7) | weapon | weapon-ballista.fbx | (7, 1.2, 7) | 0 | |
| T2 | (9,4) | tower | tower-round-build-b.fbx | (9, 0.2, 4) | 0 | bridge 2, z=3 pass (x=5..10), x=11 column — **chokepoint 2** |
| T2 | (9,4) | weapon | weapon-cannon.fbx | (9, 1.2, 4) | 180 | |
| T3 | (10,7) | bottom | tower-square-bottom-a.fbx | (10, 0.2, 7) | 0 | x=11 column, east end of z=8 pass, bridge 1 |
| T3 | (10,7) | middle | tower-square-middle-a.fbx | (10, 0.7, 7) | 0 | |
| T3 | (10,7) | top | tower-square-top-a.fbx | (10, 1.2, 7) | 0 | |
| T3 | (10,7) | weapon | weapon-turret.fbx | (10, 1.7, 7) | 90 | |
| T4 | (5,4) | bottom | tower-round-bottom-a.fbx | (5, 0.2, 4) | 0 | z=3 pass west end, x=4 exit approach, bridge 2 |
| T4 | (5,4) | middle | tower-round-top-b.fbx | (5, 0.8, 4) | 0 | |
| T4 | (5,4) | weapon | weapon-catapult.fbx | (5, 1.3, 4) | 270 | |

All tower pieces scale (1,1,1). Weapons scale (1,1,1).

## 7. Props group (`Props`) — 18 small `detail-*` props, `y = 0.2`

All on plain fill cells (never path, river, decoration, premium, base, or the exit tile).
Scale is uniform (s,s,s). Rotation is Y only.

| # | Cell | Asset | Position | RotY | Scale |
|---|---|---|---|---|---|
| Cluster A — rocks beside the spawn leg ||||||
| 1 | (1,10) | detail-rocks-large.fbx | (1.2, 0.2, 10.1) | 12 | 1.0 |
| 2 | (1,9) | detail-tree.fbx | (0.8, 0.2, 9.3) | 351 | 1.3 |
| 3 | (0,9) | detail-rocks.fbx | (0.2, 0.2, 8.8) | 8 | 0.8 |
| Cluster B — north bank meadow above the z=8 pass ||||||
| 4 | (5,10) | detail-tree-large.fbx | (5.2, 0.2, 10.2) | 355 | 1.0 |
| 5 | (6,10) | detail-tree.fbx | (6.1, 0.2, 9.8) | 10 | 0.8 |
| 6 | (5,9) | detail-dirt.fbx | (4.8, 0.2, 9.2) | 14 | 1.3 |
| Cluster C — crystals at the river jog ||||||
| 7 | (10,10) | detail-crystal.fbx | (10.2, 0.2, 10.3) | 6 | 1.3 |
| 8 | (10,9) | detail-crystal-large.fbx | (9.9, 0.2, 9.1) | 348 | 1.0 |
| 9 | (11,9) | detail-crystal.fbx | (11.2, 0.2, 9.2) | 12 | 0.8 |
| Cluster D — south-west corner ||||||
| 10 | (2,1) | detail-rocks.fbx | (2.2, 0.2, 1.2) | 5 | 1.0 |
| 11 | (2,0) | detail-dirt-large.fbx | (1.8, 0.2, 0.2) | 350 | 0.8 |
| 12 | (3,1) | detail-tree-large.fbx | (2.9, 0.2, 0.9) | 13 | 1.3 |
| Cluster E — east edge beside the x=11 column ||||||
| 13 | (12,4) | detail-tree-large.fbx | (12.2, 0.2, 4.2) | 352 | 1.0 |
| 14 | (12,3) | detail-tree.fbx | (12.3, 0.2, 3.3) | 9 | 1.3 |
| 15 | (12,5) | detail-rocks.fbx | (11.8, 0.2, 5.1) | 355 | 0.8 |
| Cluster F — south bank below bridge 2 ||||||
| 16 | (6,1) | detail-dirt.fbx | (6.2, 0.2, 1.1) | 7 | 1.0 |
| 17 | (7,1) | detail-rocks-large.fbx | (6.9, 0.2, 0.9) | 349 | 1.3 |
| 18 | (6,2) | detail-tree.fbx | (5.8, 0.2, 2.0) | 11 | 0.8 |

## 8. Lighting (`Lights` group for the new lights; `Directional Light` stays at root)

| Object | Action | Values |
|---|---|---|
| Directional Light (existing — look up by name at execution time) | set transform + Light | rotation (50, 35, 0); color (1.0, 0.89, 0.72, 1); intensity 1.2; shadows Soft |
| Fill Light | new empty + `UnityEngine.Light` | position (0,0,0); rotation (30, 215, 0); type Directional; color (0.62, 0.72, 1.0, 1); intensity 0.35; shadows None |
| Keep Light | new empty + `UnityEngine.Light` | position (4, 1.4, 5.5); type Point; color (1.0, 0.62, 0.3, 1); intensity 2.5; range 4.5 |
| Spawn Light | new empty + `UnityEngine.Light` | position (2, 1.2, 11); type Point; color (0.5, 0.7, 1.0, 1); intensity 1.6; range 3.5 |
| River Light | new empty + `UnityEngine.Light` | position (8.5, 0.9, 10); type Point; color (0.45, 0.8, 1.0, 1); intensity 1.4; range 3.0 |

Note: `unity_add_component` requires the fully qualified type name `UnityEngine.Light`.

## 9. Environment

`unity_set_environment`:
- ambientMode Trilight; sky (0.75, 0.84, 0.94, 1); equator (0.79, 0.72, 0.63, 1);
  ground (0.14, 0.20, 0.12, 1)
- fogEnabled true; fogMode Exponential; fogColor (0.56, 0.64, 0.55, 1); fogDensity 0.012

## 10. Backdrop and camera

| Object | Values |
|---|---|
| Ground Backdrop | `unity_create_gameobject` primitive Plane, name `Ground Backdrop`; position (6.5, -0.05, 5.5); rotation (0,0,0); scale (6, 1, 6) → 60x60 units; material `Assets/Materials/Backdrop_DarkGreen.mat` (existing) |
| Main Camera (existing — look up by name at execution time) | position (6.5, 11, -3); rotation (60, 0, 0). Take one game-view screenshot at the end; if the board is cut off, move the camera along z only, keep the pitch. |

## 11. Execution order

1. Environment (section 9), then lighting (section 8), backdrop (section 10).
2. Create the eight group objects.
3. Path tiles (section 1) → `unity_validate_path` must return `passed: true` before step 4.
4. River tiles (section 2) → `unity_validate_path` on `River` for the rotation/scale sweep
   (two expected edge-mismatch failures on the corner tiles, see section 2 note).
5. Decoration tiles (3), fill tiles (4), base (5).
6. Towers (6), props (7).
7. Camera (10), one final game-view screenshot for the artistic check.
8. Ask the user to save the scene (Cmd+S) — the bridge has no save command.
