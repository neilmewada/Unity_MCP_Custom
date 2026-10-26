# Offset U-Bend — 9×9 grass tower-defence level

Scene: `B-L1-1` (open scene). Kit: `Assets/Demo/Models` only.
Status: built 2026-10-25 in B-L1-1; all groups validated, one deviation (see bottom).

## Approved design (approach A)

- 9×9 grid, grass theme. One spawn on the west edge, one exit on the east edge.
- Single path, four turns, 17 tiles: spawn (0,7) → east to (2,7) → south to (2,2) → east to
  (6,2) → north to (6,5) → east to exit (8,5).
- Two built towers with weapons: centre pocket (4,3) with a cannon, west pocket (1,4) with a
  ballista.
- Decoration: a tree/rock cluster in the NE pocket, a smaller one in the SW corner, one in
  the SE corner, a rock + rocks prop in the centre pocket. All remaining cells are plain
  ground (`tile.fbx`).
- Daytime lighting: warm directional key, cool directional fill, Trilight ambient, no fog,
  plus one small point light over the spawn and one over the exit to mark them.

## Conventions (memory facts relied on)

- Grid: x 0..8 west→east, z 0..8 south→north. One tile = one unit. Cell (x,z) → world
  position (x, 0, z); every kit tile is 1×1 with its pivot at the footprint centre
  (bounds −0.5..0.5 on x/z, y 0..0.2 for flat tiles) — from `unity_find_assets(includeSize)`.
- Local +Z = N, +X = E. Unity +Y rotation is clockwise from above: N→E→S→W per 90° step
  (rotY 90 maps local N to world E) — verified 2026-09-15.
- Trailing suffix = open edges at rotY 0 — verified 2026-09-15.
- `tile-straight-N_S` is N–S at rotY 0 — verified 2026-09-14.
- `tile-corner-square-N_W` opens N and W at rotY 0 — verified 2026-10-02. Hence rotY 90
  opens E+N, rotY 180 opens S+E, rotY 270 opens W+S.
- `tile-spawn-end-round-N` opens N at rotY 0; `tile-end-round-N` opens N at rotY 0 —
  verified 2026-10-02. rotY 90 → opens E, rotY 270 → opens W.
- `tile.fbx` top surface is y = 0.2, same as path tiles — verified 2026-09-16.
- Grid pieces (path, fill, full-tile decoration) only at rotY 0/90/180/270 and scale 1.
- Validator: `spawnNamePattern="spawn"`, `exitNamePattern="tile-end-round"` (not
  `end-round`, which also matches the spawn tile) — tools.md.
- *Assumed*: weapons face local +Z (N) at rotY 0 (from `weapon-ballista` bounds extending
  further on +Z). A wrong facing is cosmetic, not a connectivity issue.

## Asset heights (from bounds)

| Asset | size y | notes |
|---|---|---|
| `tile.fbx`, all path tiles | 0.20 | top at 0.2 |
| `tile-tree`, `tile-tree-double`, `tile-tree-quad` | 0.96 | full-cell |
| `tile-rock` | 0.6145 | full-cell |
| `tower-square-bottom-a/b` | 0.50 | 1×1 footprint |
| `tower-square-top-c` | 0.50 | 1×1 footprint |
| `weapon-cannon` | 0.533 | 0.6×0.6 footprint |
| `weapon-ballista` | 0.50 | 0.66×0.78 footprint |
| `detail-tree` | 0.532 | 0.35 footprint |
| `detail-tree-large` | 0.76 | 0.5 footprint |
| `detail-rocks` | 0.184 | ~0.6 footprint |
| `detail-rocks-large` | 0.415 | ~0.89 footprint |

Tower stack: bottom at y = 0.2 (tile top) → top of bottom 0.7 → top piece at y = 0.7 →
top of top piece 1.2, but `tower-square-top-c` has a recessed centre → weapon at y = 1.0.

## Map

```
z8  .  .  .  .  Q  r  .  T  p
z7  S  ─  ┐  .  .  D  R  p  .
z6  .  .  │  .  .  p  .  .  .
z5  .  .  │  .  R  .  ┌  ─  E
z4  .  W  │  .  r  .  │  .  .
z3  r  .  │  .  W  .  │  .  .
z2  .  .  └  ─  ─  ─  ┘  .  .
z1  R  .  .  .  .  .  .  .  T
z0  p  D  .  .  .  .  .  r  p
   x0  1  2  3  4  5  6  7  8
```
Legend: `S` spawn, `E` exit, `─ │ ┐ └ ┘ ┌` path, `Q` tile-tree-quad, `D` tile-tree-double,
`T` tile-tree, `R` tile-rock (full-cell decoration tiles), `W` tower on a fill tile, `p` detail
tree prop on a fill tile, `r` detail rocks prop on a fill tile, `.` plain fill.

Cell accounting: 17 path + 8 full-tile decoration + 56 fill = 81.

## Hierarchy

Top-level empty GameObjects at scene root, all at (0,0,0): `Path`, `Ground`, `Decoration`,
`Towers`, `Props`, `Lights`. Existing `Main Camera` and `Directional Light` stay at root.

## 1. Path (group `Path`) — 17 tiles, all y = 0, scale 1

Edge check column: world-space open edges after rotation.

| # | Cell | Asset | Pos | RotY | Opens | Connects to |
|---|---|---|---|---|---|---|
| 1 | (0,7) | `Assets/Demo/Models/tile-spawn-end-round-N.fbx` | (0,0,7) | 90 | E | (1,7) |
| 2 | (1,7) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (1,0,7) | 90 | W,E | (0,7),(2,7) |
| 3 | (2,7) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (2,0,7) | 270 | W,S | (1,7),(2,6) |
| 4 | (2,6) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,6) | 0 | N,S | (2,7),(2,5) |
| 5 | (2,5) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,5) | 0 | N,S | (2,6),(2,4) |
| 6 | (2,4) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,4) | 0 | N,S | (2,5),(2,3) |
| 7 | (2,3) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,3) | 0 | N,S | (2,4),(2,2) |
| 8 | (2,2) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (2,0,2) | 90 | E,N | (3,2),(2,3) |
| 9 | (3,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,2) | 90 | W,E | (2,2),(4,2) |
| 10 | (4,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (4,0,2) | 90 | W,E | (3,2),(5,2) |
| 11 | (5,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (5,0,2) | 90 | W,E | (4,2),(6,2) |
| 12 | (6,2) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (6,0,2) | 0 | N,W | (6,3),(5,2) |
| 13 | (6,3) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,3) | 0 | N,S | (6,4),(6,2) |
| 14 | (6,4) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,4) | 0 | N,S | (6,5),(6,3) |
| 15 | (6,5) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (6,0,5) | 180 | S,E | (6,4),(7,5) |
| 16 | (7,5) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (7,0,5) | 90 | W,E | (6,5),(8,5) |
| 17 | (8,5) | `Assets/Demo/Models/tile-end-round-N.fbx` | (8,0,5) | 270 | W | (7,5) |

After placing: `unity_validate_path(groupInstanceId=<Path>, spawnNamePattern="spawn",
exitNamePattern="tile-end-round")` must return `passed: true` before anything else is placed.

## 2. Full-tile decoration (group `Decoration`) — 8 tiles, all y = 0, scale 1

| Cell | Asset | Pos | RotY |
|---|---|---|---|
| (4,8) | `Assets/Demo/Models/tile-tree-quad.fbx` | (4,0,8) | 0 |
| (5,7) | `Assets/Demo/Models/tile-tree-double.fbx` | (5,0,7) | 90 |
| (7,8) | `Assets/Demo/Models/tile-tree.fbx` | (7,0,8) | 180 |
| (6,7) | `Assets/Demo/Models/tile-rock.fbx` | (6,0,7) | 0 |
| (0,1) | `Assets/Demo/Models/tile-rock.fbx` | (0,0,1) | 90 |
| (1,0) | `Assets/Demo/Models/tile-tree-double.fbx` | (1,0,0) | 270 |
| (8,1) | `Assets/Demo/Models/tile-tree.fbx` | (8,0,1) | 0 |
| (4,5) | `Assets/Demo/Models/tile-rock.fbx` | (4,0,5) | 180 |

## 3. Ground fill (group `Ground`) — 56 × `Assets/Demo/Models/tile.fbx`, y = 0, rotY 0, scale 1

Position (x, 0, z) for every cell listed:

| Row | x values | count |
|---|---|---|
| z=8 | 0, 1, 2, 3, 5, 6, 8 | 7 |
| z=7 | 3, 4, 7, 8 | 4 |
| z=6 | 0, 1, 3, 4, 5, 6, 7, 8 | 8 |
| z=5 | 0, 1, 3, 5 | 4 |
| z=4 | 0, 1, 3, 4, 5, 7, 8 | 7 |
| z=3 | 0, 1, 3, 4, 5, 7, 8 | 7 |
| z=2 | 0, 1, 7, 8 | 4 |
| z=1 | 1, 2, 3, 4, 5, 6, 7 | 7 |
| z=0 | 0, 2, 3, 4, 5, 6, 7, 8 | 8 |

## 4. Towers (group `Towers`) — on fill cells (4,3) and (1,4), scale 1

| Tower | Part | Asset | Pos | RotY |
|---|---|---|---|---|
| T1 (4,3) | bottom | `Assets/Demo/Models/tower-square-bottom-a.fbx` | (4, 0.2, 3) | 0 |
| T1 (4,3) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (4, 0.7, 3) | 0 |
| T1 (4,3) | weapon | `Assets/Demo/Models/weapon-cannon.fbx` | (4, 1.0, 3) | 270 (faces W leg at x=2) |
| T2 (1,4) | bottom | `Assets/Demo/Models/tower-square-bottom-b.fbx` | (1, 0.2, 4) | 0 |
| T2 (1,4) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (1, 0.7, 4) | 0 |
| T2 (1,4) | weapon | `Assets/Demo/Models/weapon-ballista.fbx` | (1, 1.0, 4) | 90 (faces E leg at x=2) |

Coverage: T1 sees legs x=2 (z 2..7), z=2 (x 2..6) and x=6 (z 2..5). T2 sees the spawn run
(z=7) and leg x=2.

## 5. Small props (group `Props`) — on fill cells, y = 0.2 (tile top), free rotation/scale

| Cell | Asset | Pos | RotY | Scale |
|---|---|---|---|---|
| (8,8) | `Assets/Demo/Models/detail-tree-large.fbx` | (8.15, 0.2, 8.15) | 20 | 1.2 |
| (5,8) | `Assets/Demo/Models/detail-rocks.fbx` | (5.2, 0.2, 8.2) | 70 | 0.9 |
| (7,7) | `Assets/Demo/Models/detail-tree.fbx` | (7.2, 0.2, 7.3) | 140 | 0.85 |
| (5,6) | `Assets/Demo/Models/detail-tree.fbx` | (5.3, 0.2, 6.25) | 300 | 1.0 |
| (4,4) | `Assets/Demo/Models/detail-rocks.fbx` | (4.15, 0.2, 4.1) | 45 | 1.1 |
| (0,3) | `Assets/Demo/Models/detail-rocks-large.fbx` | (0, 0.2, 3.1) | 10 | 0.8 |
| (0,0) | `Assets/Demo/Models/detail-tree-large.fbx` | (0.15, 0.2, -0.15) | 35 | 1.3 |
| (7,0) | `Assets/Demo/Models/detail-rocks-large.fbx` | (7.0, 0.2, 0.0) | 95 | 1.0 |
| (8,0) | `Assets/Demo/Models/detail-tree.fbx` | (8.25, 0.2, 0.25) | 200 | 0.95 |

Scale is uniform (s, s, s). Clusters: NE = (4,8)Q,(5,7)D,(7,8)T,(6,7)R + props (8,8),(5,8),
(7,7); SW = (0,1)R,(1,0)D + props (0,0),(0,3); SE = (8,1)T + props (7,0),(8,0); centre =
(4,5)R + prop (4,4) + prop (5,6).

## 6. Lighting and environment

Environment (`unity_set_environment`): `ambientMode="Trilight"`,
`ambientSkyColor=(0.55,0.75,1.0,1)`, `ambientEquatorColor=(0.62,0.66,0.58,1)`,
`ambientGroundColor=(0.22,0.28,0.18,1)`, `fogEnabled=false`.

| Object | Where | Settings |
|---|---|---|
| `Directional Light` (existing, key) | rotation (48, −35, 0) | Light: type Directional, color (1.0, 0.93, 0.80), intensity 1.3, shadows Soft |
| `Fill Light` (new, under `Lights`) | pos (0,10,0), rotation (30, 140, 0) | add `UnityEngine.Light`: type Directional, color (0.60, 0.72, 1.0), intensity 0.35, shadows None |
| `Spawn Light` (new, under `Lights`) | pos (0, 1.2, 7) | add `UnityEngine.Light`: type Point, color (0.45, 0.70, 1.0), intensity 2.0, range 3.0 |
| `Exit Light` (new, under `Lights`) | pos (8, 1.2, 5) | add `UnityEngine.Light`: type Point, color (1.0, 0.65, 0.35), intensity 2.0, range 3.0 |

## 7. Camera

`Main Camera`: position (4, 9, −3), rotation (52, 0, 0) — looks at the grid centre (4,0,4)
from the south, slightly above.

## Execution order

1. Environment + lights (section 6), camera (7).
2. Create the six groups.
3. Path (section 1) → `unity_validate_path` → must pass.
4. Decoration (2), Ground (3), Towers (4), Props (5) — one batch each.
5. Final `unity_validate_path` on `Path`; one screenshot to eye-check; ask the user to save
   the scene (no save command exists).

## Deviations

- Towers T1 and T2, weapon y: 1.2 → 1.0 — user eye-check: `tower-square-top-c` has a recessed centre, so a weapon at the piece's bounds.max.y hovers.
