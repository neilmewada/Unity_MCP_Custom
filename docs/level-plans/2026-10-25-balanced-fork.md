# Balanced Fork — 12×12 grass tower-defence level

Scene: `B-L2-1` (open scene, empty apart from `Main Camera` and `Directional Light`).
Kit: `Assets/Demo/Models` only (grass variants, no `snow-*`).
Status: spec written 2026-10-25, built 2026-10-25 in `B-L2-1` (all groups match the spec; validator passed).

## Approved design (Approach A)

- 12×12 grid, grass theme. One spawn on the south edge at (5,0), one exit on the north edge
  at (5,11).
- The path runs north from the spawn, splits at (5,2) into two branches of equal length
  (12 tiles each), and the branches rejoin at a merge tile (5,9) two cells south of the exit.
  - **West branch (ground)** runs west along z=2, north up x=2, and east along z=9.
  - **East branch (mesa)** runs east along z=2, north up x=8, climbs a path ramp onto a raised
    4×4 plateau (x 7..10, z 4..7, top surface y = 0.4), crosses the top, descends a path ramp
    on the north face, continues north and turns west along z=9 to the merge.
- Chokepoints (single-lane shared segments): the spawn corridor (5,0)–(5,1) flanked by rock
  tiles at (4,1) and (6,1); the exit corridor (5,10)–(5,11) flanked by crystal tiles at
  (4,10) and (6,10). The two plateau ramps (8,4) and (8,7) are single-tile necks on the
  east branch.
- Three built tower spots with weapons: T1 at (4,3) inside the fork, T2 on the plateau top
  at (9,6), T3 at (6,8) inside the merge. All other plain fill cells remain buildable.
- Focal point: the plateau on the east third of the map, with the T2 tower and a
  `wood-structure` ruin on top, lit by its own warm point light.
- Decoration: tree/rock/hill tiles clustered in the four corners and along the west and east
  strips, crystals at the exit, plus 22 small detail props at varied scale and rotation.
- Lighting: warm directional key, cool directional fill, Trilight ambient, subtle exponential
  fog, point lights marking spawn (cool), exit (warm) and the mesa (warm).

Assumptions made without asking (low stakes): grass variant of the kit; square tower family;
`tile-end-round-N` rotated 180 as the exit tile; daytime mood; rectangular one-step plateau
(the concave inner-corner piece is unverified, so no L-shaped plateau).

## Conventions (memory facts relied on)

- Grid: x 0..11 west→east, z 0..11 south→north. One tile = one unit. Cell (x,z) → world
  position (x, y, z); every 1×1 kit tile has its pivot at the footprint centre
  (bounds −0.5..0.5 on x/z) — from `unity_find_assets(includeSize)` 2026-10-25.
- Local +Z = N, +X = E. Unity +Y rotation is clockwise from above: N→E→S→W per 90° step
  (rotY 90 maps local N to world E, local E to world S, local W to world N) — verified
  2026-09-15.
- Trailing suffix = open edges at rotY 0 — verified 2026-09-15.
- `tile-straight-N_S` is N–S at rotY 0 — verified 2026-09-14. rotY 90 → E–W.
- `tile-corner-square-N_W` opens N and W at rotY 0 — verified 2026-10-02. rotY 90 → E+N,
  rotY 180 → S+E, rotY 270 → W+S.
- `tile-split-3way-E_N_W` opens E, N, W at rotY 0 — verified 2026-09-15. rotY 180 maps
  local E→W, N→S, W→E, so it opens W, S, E.
- `tile-spawn-end-round-N` opens N at rotY 0; `tile-end-round-N` opens N at rotY 0 —
  verified 2026-10-02. rotY 180 → opens S.
- `tile.fbx` top surface is y = 0.2 — verified 2026-09-16. Plateau top = `tile.fbx` at y=0
  plus a second `tile.fbx` (or a path tile) at y = 0.2, giving a surface at y = 0.4 —
  verified 2026-10-02.
- `tile-slope-rampN-nopath`: at rotY 0 the S edge is high (0.4) and the surface descends to
  0.2 at the N edge. Every plateau face ramp faces away from the interior: rotY 0 on the north
  face, 90 east, 180 south, 270 west — verified 2026-10-02 (validator on a 6×4 plateau).
- `tile-corner-outer-rampN_E-nopath`: convex corner, rotY 0 = NE corner (high point SW).
  Plateau rotations NE 0 / SE 90 / SW 180 / NW 270 — verified 2026-10-02, user-confirmed.
- `tile-straight-slope-rampN-N_S`: path ramp open N and S, descends toward N at rotY 0 (S edge
  at 0.4, N edge at 0.2) — verified 2026-10-02, user-confirmed. rotY 180 → descends toward S
  (N edge high). It shares the profile of `tile-slope-rampN-nopath` at the same rotation, so
  it replaces a face slope tile without breaking the side seams.
- Square tower stack on a surface at height h: `tower-square-bottom-*` (0.5 tall) at y = h,
  `tower-square-top-c` (0.5 tall) at y = h + 0.5, weapon at y = h + 0.8 because the top
  piece's centre is recessed (weapon at bounds.max.y hovers) — verified 2026-10-25,
  user-confirmed.
- Grid pieces (path, plateau, fill, full-tile decoration) only at rotY 0/90/180/270 and
  scale 1. Only the small `detail-*` props get free rotation and scale.
- Validator: `spawnNamePattern="spawn"`, `exitNamePattern="tile-end-round"` (not
  `end-round`, which also matches the spawn tile) — tools.md. Validate the `Path` and
  `Plateau` groups together via `instanceIds` so every ramp seam is covered.
- *Assumed*: weapons face local +Z (N) at rotY 0 (from `weapon-ballista` bounds extending
  further on +Z). Wrong facing is cosmetic only.
- *Assumed / not yet exercised*: the validator connects a path ramp tile (bounds y 0..0.4)
  to a path tile stacked at y = 0.2 on the plateau top. If the validator reports the
  (8,4)↔(8,5) or (8,7)↔(8,6) link as missing, confirm the seam check passes and the tile
  transforms match this spec before treating it as a placement bug.

## Asset heights (from bounds, `unity_find_assets(includeSize=True)`, 2026-10-25)

| Asset | size (x, y, z) | notes |
|---|---|---|
| `tile.fbx`, all flat path tiles, `tile-split-3way-E_N_W` | 1 × 0.20 × 1 | top at 0.2 |
| `tile-slope-rampN-nopath`, `tile-corner-outer-rampN_E-nopath`, `tile-straight-slope-rampN-N_S` | 1 × 0.40 × 1 | high edge 0.4, low edge 0.2 |
| `tile-tree`, `tile-tree-double`, `tile-tree-quad` | 1 × 0.96 × 1 | full-cell |
| `tile-rock`, `tile-hill` | 1 × 0.6145 × 1 | full-cell |
| `tile-crystal` | 1 × 0.7518 × 1 | full-cell |
| `wood-structure` | 1 × 0.50 × 1 | 1×1 footprint |
| `tower-square-bottom-a/b/c` | 1 × 0.50 × 1 | |
| `tower-square-top-c` | 1 × 0.50 × 1 | recessed centre |
| `weapon-cannon` | 0.6 × 0.533 × 0.6 | |
| `weapon-ballista` | 0.66 × 0.50 × 0.78 | |
| `weapon-turret` | 0.51 × 0.53 × 0.62 | |
| `detail-tree` | 0.35 × 0.532 × 0.35 | |
| `detail-tree-large` | 0.5 × 0.76 × 0.5 | |
| `detail-rocks` | 0.60 × 0.184 × 0.61 | |
| `detail-rocks-large` | 0.89 × 0.415 × 0.86 | |
| `detail-crystal` | 0.25 × 0.425 × 0.29 | |

Ground tower stack: bottom at y = 0.2, top at 0.7, weapon at 1.0.
Plateau tower stack (surface 0.4): bottom at y = 0.4, top at 0.9, weapon at 1.2.

## Map

```
z11  Q  D  T  .  .  E  .  H  .  T  D  Q
z10  D  .  .  .  C  │  C  .  .  R  .  T
z9   H  .  ┌  ─  ─  M  ─  ─  ┐  .  .  D
z8   .  .  │  .  .  .  W3 .  │  R  .  H
z7   T  .  │  .  H  .  .  c  ▽  s  c  T
z6   .  R  │  .  .  .  .  s  ║  W2 s  .
z5   D  .  │  .  .  R  .  s  ║  Ws s  R
z4   .  H  │  .  .  .  .  c  △  s  c  D
z3   T  .  │  .  W1 .  .  .  │  R  .  .
z2   R  .  └  ─  ─  Y  ─  ─  ┘  .  H  T
z1   D  .  .  .  R  │  R  .  .  .  .  D
z0   Q  T  .  .  .  S  .  H  .  T  D  Q
    x0  1  2  3  4  5  6  7  8  9  10 11
```

Legend: `S` spawn (opens N), `E` exit (opens S), `Y` split 3-way (W,S,E), `M` merge 3-way
(E,N,W), `─ │ ┌ ┐ └ ┘` ground path, `△` ramp up (north edge high), `▽` ramp down (south
edge high), `║` path on the plateau top (y = 0.2 on a base tile), `c` plateau convex corner,
`s` plateau face slope, `Ws` wood-structure on plateau-top fill, `W1/W2/W3` towers (W1, W3
on ground fill; W2 on plateau-top fill), `Q/D/T` tree tiles (quad/double/single), `R` rock
tile, `H` hill tile, `C` crystal tile, `.` plain ground fill (`tile.fbx`).

Cell accounting: 26 ground-level path + 16 plateau footprint cells (12 ring = 4 corners +
6 slopes + 2 path ramps, plus 4 interior, 2 of which carry path) +
40 full-tile decoration + 62 ground fill = 144.

## Hierarchy

Top-level empty GameObjects at scene root, all at (0,0,0): `Path`, `Plateau`, `Ground`,
`Decoration`, `Towers`, `Props`, `Lights`. Existing `Main Camera` and `Directional Light`
stay at root.

## 1. Path (group `Path`) — 30 tiles, scale 1

"Opens" = world-space open edges after rotation. Tiles marked **top** sit at y = 0.2 on a
plateau base tile (section 2); all others at y = 0.

| # | Cell | Asset | Pos | RotY | Opens | Connects to |
|---|---|---|---|---|---|---|
| 1 | (5,0) | `Assets/Demo/Models/tile-spawn-end-round-N.fbx` | (5,0,0) | 0 | N | (5,1) |
| 2 | (5,1) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (5,0,1) | 0 | N,S | (5,0),(5,2) |
| 3 | (5,2) | `Assets/Demo/Models/tile-split-3way-E_N_W.fbx` | (5,0,2) | 180 | W,S,E | (4,2),(5,1),(6,2) |
| 4 | (4,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (4,0,2) | 90 | E,W | (5,2),(3,2) |
| 5 | (3,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,2) | 90 | E,W | (4,2),(2,2) |
| 6 | (2,2) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (2,0,2) | 90 | E,N | (3,2),(2,3) |
| 7 | (2,3) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,3) | 0 | N,S | (2,4),(2,2) |
| 8 | (2,4) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,4) | 0 | N,S | (2,5),(2,3) |
| 9 | (2,5) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,5) | 0 | N,S | (2,6),(2,4) |
| 10 | (2,6) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,6) | 0 | N,S | (2,7),(2,5) |
| 11 | (2,7) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,7) | 0 | N,S | (2,8),(2,6) |
| 12 | (2,8) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (2,0,8) | 0 | N,S | (2,9),(2,7) |
| 13 | (2,9) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (2,0,9) | 180 | S,E | (2,8),(3,9) |
| 14 | (3,9) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,9) | 90 | E,W | (4,9),(2,9) |
| 15 | (4,9) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (4,0,9) | 90 | E,W | (5,9),(3,9) |
| 16 | (6,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,2) | 90 | E,W | (7,2),(5,2) |
| 17 | (7,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (7,0,2) | 90 | E,W | (8,2),(6,2) |
| 18 | (8,2) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (8,0,2) | 0 | N,W | (8,3),(7,2) |
| 19 | (8,3) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (8,0,3) | 0 | N,S | (8,4),(8,2) |
| 20 | (8,4) | `Assets/Demo/Models/tile-straight-slope-rampN-N_S.fbx` | (8,0,4) | 180 | N(high 0.4),S(low 0.2) | (8,5) top,(8,3) |
| 21 | (8,5) **top** | `Assets/Demo/Models/tile-straight-N_S.fbx` | (8,0.2,5) | 0 | N,S | (8,6),(8,4) |
| 22 | (8,6) **top** | `Assets/Demo/Models/tile-straight-N_S.fbx` | (8,0.2,6) | 0 | N,S | (8,7),(8,5) |
| 23 | (8,7) | `Assets/Demo/Models/tile-straight-slope-rampN-N_S.fbx` | (8,0,7) | 0 | N(low 0.2),S(high 0.4) | (8,8),(8,6) top |
| 24 | (8,8) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (8,0,8) | 0 | N,S | (8,9),(8,7) |
| 25 | (8,9) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (8,0,9) | 270 | W,S | (7,9),(8,8) |
| 26 | (7,9) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (7,0,9) | 90 | E,W | (8,9),(6,9) |
| 27 | (6,9) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,9) | 90 | E,W | (7,9),(5,9) |
| 28 | (5,9) | `Assets/Demo/Models/tile-split-3way-E_N_W.fbx` | (5,0,9) | 0 | E,N,W | (6,9),(5,10),(4,9) |
| 29 | (5,10) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (5,0,10) | 0 | N,S | (5,11),(5,9) |
| 30 | (5,11) | `Assets/Demo/Models/tile-end-round-N.fbx` | (5,0,11) | 180 | S | (5,10) |

Branch lengths between split and merge: west 12 tiles (#4–#15), east 12 tiles (#16–#27).

## 2. Plateau (group `Plateau`) — 16 pieces, scale 1

Footprint x 7..10, z 4..7. Ring = 4 corners + 6 slopes (the two remaining face cells (8,4)
and (8,7) are the path ramps in section 1). Interior = 4 base tiles at y = 0, plus 2 top
tiles at y = 0.2 on the cells that carry no path.

| Cell | Role | Asset | Pos | RotY |
|---|---|---|---|---|
| (7,4) | SW corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (7,0,4) | 180 |
| (10,4) | SE corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (10,0,4) | 90 |
| (7,7) | NW corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (7,0,7) | 270 |
| (10,7) | NE corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (10,0,7) | 0 |
| (9,4) | S face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (9,0,4) | 180 |
| (9,7) | N face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (9,0,7) | 0 |
| (7,5) | W face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (7,0,5) | 270 |
| (7,6) | W face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (7,0,6) | 270 |
| (10,5) | E face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (10,0,5) | 90 |
| (10,6) | E face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (10,0,6) | 90 |
| (8,5) | base | `Assets/Demo/Models/tile.fbx` | (8,0,5) | 0 |
| (8,6) | base | `Assets/Demo/Models/tile.fbx` | (8,0,6) | 0 |
| (9,5) | base | `Assets/Demo/Models/tile.fbx` | (9,0,5) | 0 |
| (9,6) | base | `Assets/Demo/Models/tile.fbx` | (9,0,6) | 0 |
| (9,5) | top fill | `Assets/Demo/Models/tile.fbx` | (9,0.2,5) | 0 |
| (9,6) | top fill | `Assets/Demo/Models/tile.fbx` | (9,0.2,6) | 0 |

Plateau-top surface = y 0.4 on every interior cell. Top cells (8,5) and (8,6) carry path
tiles from section 1 instead of top fill.

## 3. Full-tile decoration (group `Decoration`) — 40 tiles, y = 0, scale 1

| Cell | Asset | Pos | RotY |
|---|---|---|---|
| (0,11) | `Assets/Demo/Models/tile-tree-quad.fbx` | (0,0,11) | 0 |
| (1,11) | `Assets/Demo/Models/tile-tree-double.fbx` | (1,0,11) | 90 |
| (2,11) | `Assets/Demo/Models/tile-tree.fbx` | (2,0,11) | 180 |
| (7,11) | `Assets/Demo/Models/tile-hill.fbx` | (7,0,11) | 0 |
| (9,11) | `Assets/Demo/Models/tile-tree.fbx` | (9,0,11) | 270 |
| (10,11) | `Assets/Demo/Models/tile-tree-double.fbx` | (10,0,11) | 180 |
| (11,11) | `Assets/Demo/Models/tile-tree-quad.fbx` | (11,0,11) | 90 |
| (0,10) | `Assets/Demo/Models/tile-tree-double.fbx` | (0,0,10) | 270 |
| (4,10) | `Assets/Demo/Models/tile-crystal.fbx` | (4,0,10) | 0 |
| (6,10) | `Assets/Demo/Models/tile-crystal.fbx` | (6,0,10) | 180 |
| (9,10) | `Assets/Demo/Models/tile-rock.fbx` | (9,0,10) | 90 |
| (11,10) | `Assets/Demo/Models/tile-tree.fbx` | (11,0,10) | 0 |
| (0,9) | `Assets/Demo/Models/tile-hill.fbx` | (0,0,9) | 90 |
| (11,9) | `Assets/Demo/Models/tile-tree-double.fbx` | (11,0,9) | 0 |
| (9,8) | `Assets/Demo/Models/tile-rock.fbx` | (9,0,8) | 270 |
| (11,8) | `Assets/Demo/Models/tile-hill.fbx` | (11,0,8) | 180 |
| (0,7) | `Assets/Demo/Models/tile-tree.fbx` | (0,0,7) | 0 |
| (4,7) | `Assets/Demo/Models/tile-hill.fbx` | (4,0,7) | 270 |
| (11,7) | `Assets/Demo/Models/tile-tree.fbx` | (11,0,7) | 90 |
| (1,6) | `Assets/Demo/Models/tile-rock.fbx` | (1,0,6) | 0 |
| (0,5) | `Assets/Demo/Models/tile-tree-double.fbx` | (0,0,5) | 180 |
| (5,5) | `Assets/Demo/Models/tile-rock.fbx` | (5,0,5) | 180 |
| (11,5) | `Assets/Demo/Models/tile-rock.fbx` | (11,0,5) | 90 |
| (1,4) | `Assets/Demo/Models/tile-hill.fbx` | (1,0,4) | 0 |
| (11,4) | `Assets/Demo/Models/tile-tree-double.fbx` | (11,0,4) | 270 |
| (0,3) | `Assets/Demo/Models/tile-tree.fbx` | (0,0,3) | 270 |
| (9,3) | `Assets/Demo/Models/tile-rock.fbx` | (9,0,3) | 0 |
| (0,2) | `Assets/Demo/Models/tile-rock.fbx` | (0,0,2) | 90 |
| (10,2) | `Assets/Demo/Models/tile-hill.fbx` | (10,0,2) | 180 |
| (11,2) | `Assets/Demo/Models/tile-tree.fbx` | (11,0,2) | 180 |
| (0,1) | `Assets/Demo/Models/tile-tree-double.fbx` | (0,0,1) | 0 |
| (4,1) | `Assets/Demo/Models/tile-rock.fbx` | (4,0,1) | 270 |
| (6,1) | `Assets/Demo/Models/tile-rock.fbx` | (6,0,1) | 90 |
| (11,1) | `Assets/Demo/Models/tile-tree-double.fbx` | (11,0,1) | 90 |
| (0,0) | `Assets/Demo/Models/tile-tree-quad.fbx` | (0,0,0) | 270 |
| (1,0) | `Assets/Demo/Models/tile-tree.fbx` | (1,0,0) | 0 |
| (7,0) | `Assets/Demo/Models/tile-hill.fbx` | (7,0,0) | 90 |
| (9,0) | `Assets/Demo/Models/tile-tree.fbx` | (9,0,0) | 180 |
| (10,0) | `Assets/Demo/Models/tile-tree-double.fbx` | (10,0,0) | 270 |
| (11,0) | `Assets/Demo/Models/tile-tree-quad.fbx` | (11,0,0) | 180 |

## 4. Ground fill (group `Ground`) — 62 × `Assets/Demo/Models/tile.fbx`, y = 0, rotY 0, scale 1

Position (x, 0, z) for every cell listed:

| Row | x values | count |
|---|---|---|
| z=11 | 3, 4, 6, 8 | 4 |
| z=10 | 1, 2, 3, 7, 8, 10 | 6 |
| z=9 | 1, 9, 10 | 3 |
| z=8 | 0, 1, 3, 4, 5, 6, 7, 10 | 8 |
| z=7 | 1, 3, 5, 6 | 4 |
| z=6 | 0, 3, 4, 5, 6, 11 | 6 |
| z=5 | 1, 3, 4, 6 | 4 |
| z=4 | 0, 3, 4, 5, 6 | 5 |
| z=3 | 1, 3, 4, 5, 6, 7, 10, 11 | 8 |
| z=2 | 1, 9 | 2 |
| z=1 | 1, 2, 3, 7, 8, 9, 10 | 7 |
| z=0 | 2, 3, 4, 6, 8 | 5 |

Towers T1 (4,3) and T3 (6,8) stand on fill cells from this table.

## 5. Towers and structure (group `Towers`) — scale 1

| Tower | Part | Asset | Pos | RotY |
|---|---|---|---|---|
| T1 (4,3) ground | bottom | `Assets/Demo/Models/tower-square-bottom-a.fbx` | (4, 0.2, 3) | 0 |
| T1 (4,3) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (4, 0.7, 3) | 0 |
| T1 (4,3) | weapon | `Assets/Demo/Models/weapon-cannon.fbx` | (4, 1.0, 3) | 180 (faces S, the fork) |
| T2 (9,6) plateau | bottom | `Assets/Demo/Models/tower-square-bottom-b.fbx` | (9, 0.4, 6) | 0 |
| T2 (9,6) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (9, 0.9, 6) | 0 |
| T2 (9,6) | weapon | `Assets/Demo/Models/weapon-ballista.fbx` | (9, 1.2, 6) | 270 (faces W, the top path) |
| T3 (6,8) ground | bottom | `Assets/Demo/Models/tower-square-bottom-c.fbx` | (6, 0.2, 8) | 0 |
| T3 (6,8) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (6, 0.7, 8) | 0 |
| T3 (6,8) | weapon | `Assets/Demo/Models/weapon-turret.fbx` | (6, 1.0, 8) | 0 (faces N, the merge leg) |
| Ruin (9,5) plateau | structure | `Assets/Demo/Models/wood-structure.fbx` | (9, 0.4, 5) | 90 |

Coverage: T1 sees the spawn corridor (5,0)–(5,1), the split, and both branches' first legs
(4,2)–(2,2) and (6,2)–(7,2). T2 sees the whole plateau top, both ramps, (8,3) and (8,8).
T3 sees the merge, the exit corridor, (6,9)–(7,9), (4,9), and (8,8)–(8,9).

## 6. Small props (group `Props`) — 22 props, y = 0.2 on ground fill; free rotation, uniform scale

| Cell | Asset | Pos | RotY | Scale |
|---|---|---|---|---|
| (3,11) | `Assets/Demo/Models/detail-tree-large.fbx` | (3.2, 0.2, 11.1) | 20 | 1.2 |
| (3,10) | `Assets/Demo/Models/detail-rocks.fbx` | (2.9, 0.2, 10.2) | 70 | 0.9 |
| (1,10) | `Assets/Demo/Models/detail-tree.fbx` | (1.2, 0.2, 10.3) | 150 | 0.85 |
| (8,10) | `Assets/Demo/Models/detail-tree.fbx` | (8.3, 0.2, 10.2) | 200 | 1.1 |
| (10,10) | `Assets/Demo/Models/detail-rocks-large.fbx` | (10.1, 0.2, 9.9) | 35 | 0.8 |
| (10,9) | `Assets/Demo/Models/detail-tree-large.fbx` | (10.2, 0.2, 9.2) | 310 | 1.0 |
| (9,9) | `Assets/Demo/Models/detail-crystal.fbx` | (9.1, 0.2, 9.3) | 20 | 1.3 |
| (0,6) | `Assets/Demo/Models/detail-rocks-large.fbx` | (0.0, 0.2, 6.0) | 80 | 1.0 |
| (1,8) | `Assets/Demo/Models/detail-tree.fbx` | (1.2, 0.2, 8.2) | 100 | 1.2 |
| (1,7) | `Assets/Demo/Models/detail-rocks.fbx` | (0.9, 0.2, 7.1) | 45 | 0.85 |
| (4,6) | `Assets/Demo/Models/detail-tree-large.fbx` | (4.2, 0.2, 6.2) | 60 | 0.9 |
| (3,7) | `Assets/Demo/Models/detail-rocks.fbx` | (3.1, 0.2, 7.2) | 15 | 1.1 |
| (5,4) | `Assets/Demo/Models/detail-crystal.fbx` | (5.2, 0.2, 4.1) | 250 | 1.0 |
| (6,6) | `Assets/Demo/Models/detail-rocks-large.fbx` | (6.0, 0.2, 5.9) | 120 | 0.85 |
| (3,5) | `Assets/Demo/Models/detail-tree.fbx` | (3.2, 0.2, 5.1) | 180 | 1.3 |
| (10,1) | `Assets/Demo/Models/detail-tree-large.fbx` | (10.2, 0.2, 1.2) | 10 | 1.1 |
| (9,1) | `Assets/Demo/Models/detail-rocks.fbx` | (9.1, 0.2, 0.9) | 90 | 0.9 |
| (8,0) | `Assets/Demo/Models/detail-tree.fbx` | (8.2, 0.2, 0.2) | 230 | 0.8 |
| (11,3) | `Assets/Demo/Models/detail-rocks-large.fbx` | (11.0, 0.2, 3.0) | 55 | 1.0 |
| (2,0) | `Assets/Demo/Models/detail-rocks.fbx` | (2.1, 0.2, 0.2) | 30 | 1.0 |
| (1,1) | `Assets/Demo/Models/detail-tree-large.fbx` | (1.2, 0.2, 1.1) | 290 | 1.2 |
| (1,2) | `Assets/Demo/Models/detail-crystal.fbx` | (1.1, 0.2, 2.2) | 140 | 0.9 |

Scale is uniform (s, s, s). Every prop cell is in the section-4 fill table, and no prop is
on a tower cell. Offsets keep each prop's footprint inside its own cell or over a neighbouring
fill/decoration cell, never over a path cell.

## 7. Lighting and environment

Environment (`unity_set_environment`): `ambientMode="Trilight"`,
`ambientSkyColor=(0.55,0.75,1.0,1)`, `ambientEquatorColor=(0.64,0.66,0.56,1)`,
`ambientGroundColor=(0.22,0.28,0.18,1)`, `fogEnabled=true`, `fogMode="Exponential"`,
`fogDensity=0.012`, `fogColor=(0.80,0.86,0.95,1)`.

| Object | Where | Settings |
|---|---|---|
| `Directional Light` (existing, key) | rotation (50, −30, 0) | Light: type Directional, color (1.0, 0.90, 0.74), intensity 1.4, shadows Soft |
| `Fill Light` (new, under `Lights`) | pos (0,10,0), rotation (28, 145, 0) | add `UnityEngine.Light`: type Directional, color (0.58, 0.70, 1.0), intensity 0.35, shadows None |
| `Spawn Light` (new, under `Lights`) | pos (5, 1.2, 0) | add `UnityEngine.Light`: type Point, color (0.45, 0.70, 1.0), intensity 2.0, range 3.0 |
| `Exit Light` (new, under `Lights`) | pos (5, 1.2, 11) | add `UnityEngine.Light`: type Point, color (1.0, 0.62, 0.30), intensity 2.5, range 3.5 |
| `Mesa Light` (new, under `Lights`) | pos (8.5, 2.2, 5.5) | add `UnityEngine.Light`: type Point, color (1.0, 0.85, 0.60), intensity 1.5, range 4.0 |

## 8. Camera

`Main Camera`: position (5.5, 11, −4), rotation (50, 0, 0) — looks at the grid centre
(5.5, 0, 5.5) from the south, slightly above.

## Execution order

1. Environment + lights (section 7), camera (8).
2. Create the seven groups.
3. Path (section 1) and Plateau (section 2) in one batch each → `unity_validate_path` with
   `instanceIds` = every Path + Plateau instance → must pass (warnings on plateau outer
   edges that touch ground fill are expected until Ground is placed; failures are not).
4. Decoration (3), Ground (4), Towers (5), Props (6) — one batch each.
5. Final `unity_validate_path` on Path + Plateau + Ground instance ids; one screenshot to
   eye-check; ask the user to save the scene (no save command exists).

## Deviations

(none yet)

Build 2026-10-25: every group placed exactly as specified, no tile changed. Validator notes:
- First run on Path + all 16 Plateau pieces failed with "ambiguous neighbors" on the two
  path ramps and the two plateau-top path tiles, because the base `tile.fbx` under each
  top path tile shares its footprint. Not a placement error. Re-run with the 4 base tiles
  left out of `instanceIds` → `passed: true`, all ring seams and ramp slopes checked.
- The path ramp ↔ stacked top path tile link is confirmed by the validator (the
  "assumed / not yet exercised" note above is now verified).
- Final run on Path + Plateau ring/top-fill + Ground → `passed: true`; remaining warnings
  are ring edges that face decoration tiles, which were not in the checked set.
- Props group sweep reports all 22 `detail-*` props for free rotation/scale — expected by
  design, not a defect.
