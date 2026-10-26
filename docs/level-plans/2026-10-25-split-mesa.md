# Split Mesa — 12×12 grass tower-defence level

Scene: `B-L2-1` (open scene, empty apart from `Main Camera` and `Directional Light`).
Kit: `Assets/Demo/Models` only (grass variants, no `snow-*`).
Status: spec written 2026-10-25, not yet built.

## Approved design

- 12×12 grid, grass theme. One spawn on the south edge at (6,0), one exit on the north edge
  at (8,11).
- The path runs north from the spawn, splits at (6,2) into two branches, and the branches
  rejoin at a merge tile (8,10) one cell south of the exit.
  - **Branch A (mesa branch)** continues north, climbs a ramp onto a raised 5×5 plateau
    (x 5..9, z 4..8, top surface y = 0.4), S-bends across the top, and descends a ramp on
    the north face back to ground level.
  - **Branch B (ground branch)** turns west, runs north along x = 3 past the plateau, then
    turns east along z = 10 to the merge.
- Chokepoints (single-lane shared segments): the spawn corridor (6,0)–(6,2), flanked by
  rock tiles, and the exit corridor (8,10)–(8,11), flanked by crystal tiles. The two plateau
  ramps (6,4) and (8,8) are single-tile necks on branch A.
- Three built tower spots with weapons: T1 at (7,2) beside the split, T2 on the plateau top
  at (7,7), T3 at (9,10) beside the merge. All other plain fill cells remain buildable.
- Focal point: the plateau, with the T2 tower and a `wood-structure` ruin on top.
- Decoration: tree/rock/hill tile clusters in all four corners and along the west and east
  strips, plus ~20 small detail props at varied scale and rotation.
- Lighting: warm directional key, cool directional fill, Trilight ambient, subtle exponential
  fog, point lights marking spawn (cool) and exit (warm).

Assumptions made without asking (low stakes): grass variant of the kit; square tower family;
`tile-end-round-N` as the exit tile; daytime mood.

## Conventions (memory facts relied on)

- Grid: x 0..11 west→east, z 0..11 south→north. One tile = one unit. Cell (x,z) → world
  position (x, y, z); every 1×1 kit tile has its pivot at the footprint centre
  (bounds −0.5..0.5 on x/z) — from `unity_find_assets(includeSize)`.
- Local +Z = N, +X = E. Unity +Y rotation is clockwise from above: N→E→S→W per 90° step
  (rotY 90 maps local N to world E, local E to world S, local W to world N) — verified
  2026-09-15.
- Trailing suffix = open edges at rotY 0 — verified 2026-09-15.
- `tile-straight-N_S` is N–S at rotY 0 — verified 2026-09-14. rotY 90 → E–W.
- `tile-corner-square-N_W` opens N and W at rotY 0 — verified 2026-10-02. rotY 90 → E+N,
  rotY 180 → S+E, rotY 270 → W+S.
- `tile-split-3way-E_N_W` opens E, N, W at rotY 0 — verified 2026-09-15. rotY 270 maps
  local E→N, N→W, W→S, so it opens N, W, S.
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
  it can replace a face slope tile without breaking the side seams.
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
  to a path tile stacked at y = 0.2 on the plateau top. The Plateau Horseshoe build only
  validated `nopath` ramps. If the validator reports the (6,4)↔(6,5) or (8,8)↔(8,7) link as
  missing, that is a validator-height limitation to report, not a placement bug — confirm
  the seam check passes and the tile transforms match this spec.

## Asset heights (from bounds, `unity_find_assets(includeSize=True)`)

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
z11  Q  D  R  .  .  .  .  C  E  C  T  Q
z10  T  .  .  ┌  ─  ─  ─  ─  M  W3 .  D
z9   H  .  .  │  .  .  .  .  │  .  H  R
z8   .  .  .  │  R  c  s  s  ▽  c  .  .
z7   D  .  .  │  .  s  p  W2 ║  s  .  D
z6   .  .  .  │  .  s  ╚  ═  ╝  s  R  .
z5   .  R  .  │  .  s  ║  r  Ws s  .  T
z4   .  H  .  │  H  c  △  s  s  c  .  .
z3   .  .  .  │  .  .  │  .  .  .  .  H
z2   H  .  .  ┌  ─  ─  Y  W1 .  .  R  .
z1   D  .  .  .  .  .  │  .  .  .  .  T
z0   Q  T  .  .  .  R  S  R  .  .  D  Q
    x0  1  2  3  4  5  6  7  8  9  10 11
```

Legend: `S` spawn (opens N), `E` exit (opens S), `Y` split 3-way (N,W,S), `M` merge 3-way
(N,W,S), `─ │ ┌` ground path, `△` ramp up (north face high), `▽` ramp down (south face
high), `║ ═ ╚ ╝` path on the plateau top (y = 0.2 on a base tile), `c` plateau convex
corner, `s` plateau face slope, `p` plateau-top fill with a detail tree, `r` plateau-top fill
with detail rocks, `Ws` wood-structure on plateau-top fill, `W1/W2/W3` towers (W1, W3 on
ground fill; W2 on plateau-top fill), `Q/D/T` tree tiles (quad/double/single), `R` rock
tile, `H` hill tile, `C` crystal tile, `.` plain ground fill (`tile.fbx`).

Cell accounting: 22 ground-level path + 25 plateau cells (16 ring incl. 2 path ramps + 9
interior incl. 5 path-top cells) + 31 full-tile decoration + 66 ground fill = 144.

## Hierarchy

Top-level empty GameObjects at scene root, all at (0,0,0): `Path`, `Plateau`, `Ground`,
`Decoration`, `Towers`, `Props`, `Lights`. Existing `Main Camera` and `Directional Light`
stay at root.

## 1. Path (group `Path`) — 29 tiles, scale 1

"Opens" = world-space open edges after rotation. Tiles marked **top** sit at y = 0.2 on a
plateau base tile (section 2); all others at y = 0.

| # | Cell | Asset | Pos | RotY | Opens | Connects to |
|---|---|---|---|---|---|---|
| 1 | (6,0) | `Assets/Demo/Models/tile-spawn-end-round-N.fbx` | (6,0,0) | 0 | N | (6,1) |
| 2 | (6,1) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,1) | 0 | N,S | (6,0),(6,2) |
| 3 | (6,2) | `Assets/Demo/Models/tile-split-3way-E_N_W.fbx` | (6,0,2) | 270 | N,W,S | (6,3),(5,2),(6,1) |
| 4 | (6,3) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,3) | 0 | N,S | (6,4),(6,2) |
| 5 | (6,4) | `Assets/Demo/Models/tile-straight-slope-rampN-N_S.fbx` | (6,0,4) | 180 | N(high 0.4),S(low 0.2) | (6,5) top,(6,3) |
| 6 | (6,5) **top** | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0.2,5) | 0 | N,S | (6,6),(6,4) |
| 7 | (6,6) **top** | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (6,0.2,6) | 180 | S,E | (6,5),(7,6) |
| 8 | (7,6) **top** | `Assets/Demo/Models/tile-straight-N_S.fbx` | (7,0.2,6) | 90 | E,W | (8,6),(6,6) |
| 9 | (8,6) **top** | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (8,0.2,6) | 0 | N,W | (8,7),(7,6) |
| 10 | (8,7) **top** | `Assets/Demo/Models/tile-straight-N_S.fbx` | (8,0.2,7) | 0 | N,S | (8,8),(8,6) |
| 11 | (8,8) | `Assets/Demo/Models/tile-straight-slope-rampN-N_S.fbx` | (8,0,8) | 0 | N(low 0.2),S(high 0.4) | (8,9),(8,7) top |
| 12 | (8,9) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (8,0,9) | 0 | N,S | (8,10),(8,8) |
| 13 | (8,10) | `Assets/Demo/Models/tile-split-3way-E_N_W.fbx` | (8,0,10) | 270 | N,W,S | (8,11),(7,10),(8,9) |
| 14 | (8,11) | `Assets/Demo/Models/tile-end-round-N.fbx` | (8,0,11) | 180 | S | (8,10) |
| 15 | (5,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (5,0,2) | 90 | E,W | (6,2),(4,2) |
| 16 | (4,2) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (4,0,2) | 90 | E,W | (5,2),(3,2) |
| 17 | (3,2) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (3,0,2) | 90 | E,N | (4,2),(3,3) |
| 18 | (3,3) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,3) | 0 | N,S | (3,4),(3,2) |
| 19 | (3,4) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,4) | 0 | N,S | (3,5),(3,3) |
| 20 | (3,5) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,5) | 0 | N,S | (3,6),(3,4) |
| 21 | (3,6) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,6) | 0 | N,S | (3,7),(3,5) |
| 22 | (3,7) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,7) | 0 | N,S | (3,8),(3,6) |
| 23 | (3,8) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,8) | 0 | N,S | (3,9),(3,7) |
| 24 | (3,9) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (3,0,9) | 0 | N,S | (3,10),(3,8) |
| 25 | (3,10) | `Assets/Demo/Models/tile-corner-square-N_W.fbx` | (3,0,10) | 180 | S,E | (3,9),(4,10) |
| 26 | (4,10) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (4,0,10) | 90 | E,W | (5,10),(3,10) |
| 27 | (5,10) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (5,0,10) | 90 | E,W | (6,10),(4,10) |
| 28 | (6,10) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (6,0,10) | 90 | E,W | (7,10),(5,10) |
| 29 | (7,10) | `Assets/Demo/Models/tile-straight-N_S.fbx` | (7,0,10) | 90 | E,W | (8,10),(6,10) |

## 2. Plateau (group `Plateau`) — 27 pieces, scale 1

Footprint x 5..9, z 4..8. Ring = 4 corners + 10 slopes (the two remaining face cells (6,4)
and (8,8) are the path ramps in section 1). Interior = 9 base tiles at y = 0, plus 4 top
tiles at y = 0.2 on the cells that carry no path.

| Cell | Role | Asset | Pos | RotY |
|---|---|---|---|---|
| (5,4) | SW corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (5,0,4) | 180 |
| (9,4) | SE corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (9,0,4) | 90 |
| (5,8) | NW corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (5,0,8) | 270 |
| (9,8) | NE corner | `Assets/Demo/Models/tile-corner-outer-rampN_E-nopath.fbx` | (9,0,8) | 0 |
| (7,4) | S face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (7,0,4) | 180 |
| (8,4) | S face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (8,0,4) | 180 |
| (6,8) | N face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (6,0,8) | 0 |
| (7,8) | N face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (7,0,8) | 0 |
| (5,5) | W face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (5,0,5) | 270 |
| (5,6) | W face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (5,0,6) | 270 |
| (5,7) | W face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (5,0,7) | 270 |
| (9,5) | E face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (9,0,5) | 90 |
| (9,6) | E face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (9,0,6) | 90 |
| (9,7) | E face | `Assets/Demo/Models/tile-slope-rampN-nopath.fbx` | (9,0,7) | 90 |
| (6,5) | base | `Assets/Demo/Models/tile.fbx` | (6,0,5) | 0 |
| (7,5) | base | `Assets/Demo/Models/tile.fbx` | (7,0,5) | 0 |
| (8,5) | base | `Assets/Demo/Models/tile.fbx` | (8,0,5) | 0 |
| (6,6) | base | `Assets/Demo/Models/tile.fbx` | (6,0,6) | 0 |
| (7,6) | base | `Assets/Demo/Models/tile.fbx` | (7,0,6) | 0 |
| (8,6) | base | `Assets/Demo/Models/tile.fbx` | (8,0,6) | 0 |
| (6,7) | base | `Assets/Demo/Models/tile.fbx` | (6,0,7) | 0 |
| (7,7) | base | `Assets/Demo/Models/tile.fbx` | (7,0,7) | 0 |
| (8,7) | base | `Assets/Demo/Models/tile.fbx` | (8,0,7) | 0 |
| (7,5) | top fill | `Assets/Demo/Models/tile.fbx` | (7,0.2,5) | 0 |
| (8,5) | top fill | `Assets/Demo/Models/tile.fbx` | (8,0.2,5) | 0 |
| (6,7) | top fill | `Assets/Demo/Models/tile.fbx` | (6,0.2,7) | 0 |
| (7,7) | top fill | `Assets/Demo/Models/tile.fbx` | (7,0.2,7) | 0 |

Plateau-top surface = y 0.4 on every interior cell. Top cells (6,5),(6,6),(7,6),(8,6),(8,7)
carry path tiles from section 1 instead of top fill.

## 3. Full-tile decoration (group `Decoration`) — 31 tiles, y = 0, scale 1

| Cell | Asset | Pos | RotY |
|---|---|---|---|
| (0,11) | `Assets/Demo/Models/tile-tree-quad.fbx` | (0,0,11) | 0 |
| (1,11) | `Assets/Demo/Models/tile-tree-double.fbx` | (1,0,11) | 90 |
| (2,11) | `Assets/Demo/Models/tile-rock.fbx` | (2,0,11) | 180 |
| (7,11) | `Assets/Demo/Models/tile-crystal.fbx` | (7,0,11) | 0 |
| (9,11) | `Assets/Demo/Models/tile-crystal.fbx` | (9,0,11) | 180 |
| (10,11) | `Assets/Demo/Models/tile-tree.fbx` | (10,0,11) | 270 |
| (11,11) | `Assets/Demo/Models/tile-tree-quad.fbx` | (11,0,11) | 90 |
| (0,10) | `Assets/Demo/Models/tile-tree.fbx` | (0,0,10) | 180 |
| (11,10) | `Assets/Demo/Models/tile-tree-double.fbx` | (11,0,10) | 0 |
| (0,9) | `Assets/Demo/Models/tile-hill.fbx` | (0,0,9) | 0 |
| (10,9) | `Assets/Demo/Models/tile-hill.fbx` | (10,0,9) | 90 |
| (11,9) | `Assets/Demo/Models/tile-rock.fbx` | (11,0,9) | 270 |
| (4,8) | `Assets/Demo/Models/tile-rock.fbx` | (4,0,8) | 90 |
| (0,7) | `Assets/Demo/Models/tile-tree-double.fbx` | (0,0,7) | 270 |
| (11,7) | `Assets/Demo/Models/tile-tree-double.fbx` | (11,0,7) | 180 |
| (10,6) | `Assets/Demo/Models/tile-rock.fbx` | (10,0,6) | 0 |
| (1,5) | `Assets/Demo/Models/tile-rock.fbx` | (1,0,5) | 180 |
| (11,5) | `Assets/Demo/Models/tile-tree.fbx` | (11,0,5) | 90 |
| (1,4) | `Assets/Demo/Models/tile-hill.fbx` | (1,0,4) | 270 |
| (4,4) | `Assets/Demo/Models/tile-hill.fbx` | (4,0,4) | 180 |
| (11,3) | `Assets/Demo/Models/tile-hill.fbx` | (11,0,3) | 0 |
| (0,2) | `Assets/Demo/Models/tile-hill.fbx` | (0,0,2) | 90 |
| (10,2) | `Assets/Demo/Models/tile-rock.fbx` | (10,0,2) | 270 |
| (0,1) | `Assets/Demo/Models/tile-tree-double.fbx` | (0,0,1) | 0 |
| (11,1) | `Assets/Demo/Models/tile-tree.fbx` | (11,0,1) | 180 |
| (0,0) | `Assets/Demo/Models/tile-tree-quad.fbx` | (0,0,0) | 270 |
| (1,0) | `Assets/Demo/Models/tile-tree.fbx` | (1,0,0) | 0 |
| (5,0) | `Assets/Demo/Models/tile-rock.fbx` | (5,0,0) | 0 |
| (7,0) | `Assets/Demo/Models/tile-rock.fbx` | (7,0,0) | 180 |
| (10,0) | `Assets/Demo/Models/tile-tree-double.fbx` | (10,0,0) | 90 |
| (11,0) | `Assets/Demo/Models/tile-tree-quad.fbx` | (11,0,0) | 180 |

## 4. Ground fill (group `Ground`) — 66 × `Assets/Demo/Models/tile.fbx`, y = 0, rotY 0, scale 1

Position (x, 0, z) for every cell listed:

| Row | x values | count |
|---|---|---|
| z=11 | 3, 4, 5, 6 | 4 |
| z=10 | 1, 2, 9, 10 | 4 |
| z=9 | 1, 2, 4, 5, 6, 7, 9 | 7 |
| z=8 | 0, 1, 2, 10, 11 | 5 |
| z=7 | 1, 2, 4, 10 | 4 |
| z=6 | 0, 1, 2, 4, 11 | 5 |
| z=5 | 0, 2, 4, 10 | 4 |
| z=4 | 0, 2, 10, 11 | 4 |
| z=3 | 0, 1, 2, 4, 5, 7, 8, 9, 10 | 9 |
| z=2 | 1, 2, 7, 8, 9, 11 | 6 |
| z=1 | 1, 2, 3, 4, 5, 7, 8, 9, 10 | 9 |
| z=0 | 2, 3, 4, 8, 9 | 5 |

Towers T1 (7,2) and T3 (9,10) stand on fill cells from this table.

## 5. Towers and structure (group `Towers`) — scale 1

| Tower | Part | Asset | Pos | RotY |
|---|---|---|---|---|
| T1 (7,2) ground | bottom | `Assets/Demo/Models/tower-square-bottom-a.fbx` | (7, 0.2, 2) | 0 |
| T1 (7,2) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (7, 0.7, 2) | 0 |
| T1 (7,2) | weapon | `Assets/Demo/Models/weapon-cannon.fbx` | (7, 1.0, 2) | 270 (faces W, the split) |
| T2 (7,7) plateau | bottom | `Assets/Demo/Models/tower-square-bottom-b.fbx` | (7, 0.4, 7) | 0 |
| T2 (7,7) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (7, 0.9, 7) | 0 |
| T2 (7,7) | weapon | `Assets/Demo/Models/weapon-ballista.fbx` | (7, 1.2, 7) | 180 (faces S, the top bend) |
| T3 (9,10) ground | bottom | `Assets/Demo/Models/tower-square-bottom-c.fbx` | (9, 0.2, 10) | 0 |
| T3 (9,10) | top | `Assets/Demo/Models/tower-square-top-c.fbx` | (9, 0.7, 10) | 0 |
| T3 (9,10) | weapon | `Assets/Demo/Models/weapon-turret.fbx` | (9, 1.0, 10) | 270 (faces W, the merge) |
| Ruin (8,5) plateau | structure | `Assets/Demo/Models/wood-structure.fbx` | (8, 0.4, 5) | 90 |

Coverage: T1 sees the spawn corridor (6,0)–(6,3), the split, and branch B's first leg
(5,2)–(3,2). T2 sees the whole plateau top bend, both ramps, and (8,9)–(8,11). T3 sees the
merge, exit, (8,9) and branch B's last leg (5,10)–(7,10).

## 6. Small props (group `Props`) — y = 0.2 on ground fill, y = 0.4 on plateau-top fill; free rotation, uniform scale

| Cell | Asset | Pos | RotY | Scale |
|---|---|---|---|---|
| (4,11) | `Assets/Demo/Models/detail-tree-large.fbx` | (4.2, 0.2, 11.2) | 25 | 1.2 |
| (3,11) | `Assets/Demo/Models/detail-rocks.fbx` | (3.1, 0.2, 10.8) | 60 | 0.9 |
| (1,10) | `Assets/Demo/Models/detail-tree.fbx` | (1.3, 0.2, 10.2) | 140 | 0.85 |
| (1,9) | `Assets/Demo/Models/detail-rocks-large.fbx` | (1.0, 0.2, 9.0) | 15 | 0.8 |
| (0,8) | `Assets/Demo/Models/detail-tree-large.fbx` | (0.2, 0.2, 8.1) | 300 | 1.0 |
| (10,10) | `Assets/Demo/Models/detail-tree.fbx` | (10.2, 0.2, 10.3) | 200 | 1.1 |
| (9,9) | `Assets/Demo/Models/detail-crystal.fbx` | (9.1, 0.2, 9.2) | 20 | 1.3 |
| (7,9) | `Assets/Demo/Models/detail-crystal.fbx` | (7.2, 0.2, 9.1) | 250 | 1.0 |
| (11,8) | `Assets/Demo/Models/detail-rocks-large.fbx` | (11.0, 0.2, 8.0) | 80 | 1.0 |
| (10,4) | `Assets/Demo/Models/detail-tree-large.fbx` | (10.3, 0.2, 4.2) | 45 | 0.9 |
| (11,4) | `Assets/Demo/Models/detail-rocks.fbx` | (11.1, 0.2, 4.1) | 120 | 1.2 |
| (10,1) | `Assets/Demo/Models/detail-tree.fbx` | (10.2, 0.2, 1.3) | 10 | 1.3 |
| (9,0) | `Assets/Demo/Models/detail-rocks-large.fbx` | (9.0, 0.2, 0.1) | 95 | 0.85 |
| (7,1) | `Assets/Demo/Models/detail-rocks.fbx` | (7.1, 0.2, 0.9) | 75 | 0.9 |
| (1,1) | `Assets/Demo/Models/detail-tree-large.fbx` | (1.2, 0.2, 1.1) | 230 | 1.1 |
| (2,0) | `Assets/Demo/Models/detail-rocks.fbx` | (2.2, 0.2, 0.2) | 30 | 1.0 |
| (0,3) | `Assets/Demo/Models/detail-tree.fbx` | (0.2, 0.2, 3.2) | 170 | 0.9 |
| (2,6) | `Assets/Demo/Models/detail-rocks.fbx` | (2.1, 0.2, 6.2) | 55 | 0.8 |
| (7,5) plateau | `Assets/Demo/Models/detail-rocks.fbx` | (7.1, 0.4, 5.1) | 40 | 1.0 |
| (6,7) plateau | `Assets/Demo/Models/detail-tree.fbx` | (6.2, 0.4, 7.2) | 110 | 1.2 |

Scale is uniform (s, s, s). All ground-level prop cells are in the section-4 fill table;
(7,5) and (6,7) are plateau top-fill cells from section 2.

## 7. Lighting and environment

Environment (`unity_set_environment`): `ambientMode="Trilight"`,
`ambientSkyColor=(0.55,0.75,1.0,1)`, `ambientEquatorColor=(0.64,0.66,0.56,1)`,
`ambientGroundColor=(0.22,0.28,0.18,1)`, `fogEnabled=true`, `fogMode="Exponential"`,
`fogDensity=0.012`, `fogColor=(0.80,0.86,0.95,1)`.

| Object | Where | Settings |
|---|---|---|
| `Directional Light` (existing, key) | rotation (50, −30, 0) | Light: type Directional, color (1.0, 0.90, 0.74), intensity 1.4, shadows Soft |
| `Fill Light` (new, under `Lights`) | pos (0,10,0), rotation (28, 145, 0) | add `UnityEngine.Light`: type Directional, color (0.58, 0.70, 1.0), intensity 0.35, shadows None |
| `Spawn Light` (new, under `Lights`) | pos (6, 1.2, 0) | add `UnityEngine.Light`: type Point, color (0.45, 0.70, 1.0), intensity 2.0, range 3.0 |
| `Exit Light` (new, under `Lights`) | pos (8, 1.2, 11) | add `UnityEngine.Light`: type Point, color (1.0, 0.62, 0.30), intensity 2.5, range 3.5 |
| `Mesa Light` (new, under `Lights`) | pos (7, 2.2, 6) | add `UnityEngine.Light`: type Point, color (1.0, 0.85, 0.60), intensity 1.5, range 4.0 |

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
