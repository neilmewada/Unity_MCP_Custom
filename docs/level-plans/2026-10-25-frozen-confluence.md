# Frozen Confluence — 16×14 snow tower-defence level

Scene: `B-L3-1` (open scene, empty apart from `Main Camera` and `Directional Light`).
Kit: `Assets/Demo/Models` only, snow variants (`snow-*`) for every tile and prop; grass-named
assets are used only where the kit has no snow version (tower pieces, weapons).
Status: built 2026-10-25 in `B-L3-1`; validator passed on Path + Plateau (first run, no
corrections). See Deviations at the bottom.

## Approved design (approach A)

- 16×14 grid, snow theme. Two spawns: west edge at (0,11) opening east, south edge at (3,0)
  opening north. One exit on the east edge at (15,9) opening west.
- The west spawn runs east along z = 11, turns south down x = 3 and meets the south spawn's
  leg (x = 3, z 0..6) at a 3-way merge at (3,7). The merged path goes east through a
  one-tile neck at (4,7), climbs a path ramp at (5,7) onto a 5×4 plateau (x 5..9, z 5..8,
  top surface y = 0.4), S-bends across the top ((6,7) → (6,6) → (7,6) → (8,6)), descends a
  path ramp at (9,6), crosses the river on a bridge at (11,6), and on the far bank turns
  north up x = 13 and east along z = 9 to the exit.
- River: `snow-tile-river-straight` along x = 11 from z = 0 to z = 13 (13 tiles), with the
  bridge replacing (11,6). The only crossing.
- Chokepoints (single-lane, flanked by full-tile obstacles): west spawn corridor
  (0,11)–(2,11) between hill/rock tiles ((0,10), (1,10) south; (0,12), (1,12), (2,12), (3,12)
  north); the merge-to-ramp neck (4,7) between a rock tile
  (4,6) and a hill tile (4,8); the bridge (11,6) with river on both sides. The two plateau
  ramps are also single-tile necks.
- Four towers with weapons: W1 at (1,9) ballista covering both spawn legs, W2 at (7,7) on
  the plateau top with a cannon covering both ramps, W3 at (10,5) turret covering the
  descent and bridge, W4 at (14,7) catapult covering the far-bank run to the exit.
- Focal landmark near the exit: two `snow-wood-structure-high` pieces at (14,10) and (15,10)
  directly north of the exit, framed by crystal tiles at (14,8), (15,8), (14,11) and a hill
  at (15,11), lit by a warm point light.
- Props: eleven `snow-detail-*` clusters of 3–5 pieces at varied scale and rotation, kept
  off path edges. Full-tile tree/rock/hill/crystal clusters in all four corners and along
  both banks.
- Lighting: low warm key directional light from the south-west, cool blue fill directional,
  Trilight ambient (pale blue sky / slate equator / dark blue ground), light exponential
  fog, warm point light at the landmark, cool point lights at the spawns and crystal
  clusters. Camera framed for a 3/4 portfolio shot.

Assumptions made without asking (low stakes): square tower family; `snow-tile-spawn-end-N`
for both spawns (the round snow spawn is still labelled with its pre-correction `S` and is
not used); `snow-tile-end-round-N` as the exit; cold late-afternoon mood.

## Step 0 — asset renames (approved 2026-10-25, do this before any placement)

The validator parses open edges and ramp directions from the asset filename. Rename these
six snow assets on disk, moving the `.meta` with each file so the GUID survives:

```
cd /Users/neelmewada/Projects/Unity_MCP_Custom/Assets/Demo/Models
git mv snow-tile-straight.fbx               snow-tile-straight-N_S.fbx
git mv snow-tile-straight.fbx.meta          snow-tile-straight-N_S.fbx.meta
git mv snow-tile-split.fbx                  snow-tile-split-3way-E_N_W.fbx
git mv snow-tile-split.fbx.meta             snow-tile-split-3way-E_N_W.fbx.meta
git mv snow-tile-river-bridge.fbx           snow-tile-river-bridge-E_W.fbx
git mv snow-tile-river-bridge.fbx.meta      snow-tile-river-bridge-E_W.fbx.meta
git mv snow-tile-straight-slope.fbx         snow-tile-straight-slope-rampN-N_S.fbx
git mv snow-tile-straight-slope.fbx.meta    snow-tile-straight-slope-rampN-N_S.fbx.meta
git mv snow-tile-slope.fbx                  snow-tile-slope-rampN-nopath.fbx
git mv snow-tile-slope.fbx.meta             snow-tile-slope-rampN-nopath.fbx.meta
git mv snow-tile-corner-outer-nopath.fbx    snow-tile-corner-outer-rampN_E-nopath.fbx
git mv snow-tile-corner-outer-nopath.fbx.meta snow-tile-corner-outer-rampN_E-nopath.fbx.meta
```

Then force an asset refresh (the bridge only refreshes on material creation — tools.md):
`unity_create_material_asset` to `Assets/Materials/_refresh.mat`, then confirm with
`unity_find_assets(folders=["Assets/Demo/Models"], nameContains="snow-tile-straight")` that
the new names resolve. Delete `_refresh.mat` afterwards (or leave it; it is harmless).

Each new name is a *claim* copied from the grass sibling. Verify before building the path:

1. Path tiles (straight, split, bridge, corner): batch-instantiate one of each at rotY 0 in
   a row at z = 20 (`snow-tile-straight-N_S` at x = 0, `snow-tile-split-3way-E_N_W` at x = 1,
   `snow-tile-river-bridge-E_W` at x = 2, `snow-tile-corner-square-N_W` at x = 3), put
   `Main Camera` at (1.5, 8, 20) rot (90, 0, 0), `unity_screenshot(view="game")`. Image
   top = N, right = E. Expect: straight open N and S; split open E, N and W (closed S);
   bridge deck E–W with water N–S; corner open N and W. The corner is included because it is
   the one *assumed* path tile the validator cannot catch (a consistently mislabelled corner
   is self-consistent and passes). Destroy the four and restore the camera (section 9)
   afterwards.
2. Ramp tiles: no screenshot — the validator checks `ramp<dirs>` tokens against the mesh.
   The first `unity_validate_path` run on the plateau (section 10) will fail with "ramp edge
   is not lower than the tile centre" for any mislabelled slope. If that happens, the snow
   mesh differs from grass: re-run the cheap check on that tile and rename to the token the
   mesh actually has; do not rotate tiles to compensate.

Record the outcome of both checks in `docs/memory/kits/Assets__Demo__Models.md` (section 11).

## Conventions (memory facts relied on)

- Grid: x 0..15 west→east, z 0..13 south→north. One tile = one unit. Cell (x,z) → world
  position (x, y, z); every 1×1 kit tile has its pivot at the footprint centre (bounds
  −0.5..0.5 on x/z) — `unity_find_assets(includeSize)` 2026-10-25.
- Local +Z = N, +X = E. Unity +Y rotation is clockwise from above: N→E→S→W per 90° step
  (rotY 90 maps local N→E, E→S, S→W, W→N; rotY 180 N→S, E→W; rotY 270 N→W, E→N, S→E, W→S)
  — verified 2026-09-15.
- Trailing suffix = open edges at rotY 0 — verified 2026-09-15.
- `snow-tile-straight-N_S` (renamed): N–S at rotY 0 — grass sibling verified 2026-09-14;
  "all straight tiles incl. snow variants" user-confirmed 2026-09-14. rotY 90 → E–W.
- `snow-tile-corner-square-N_W` opens N and W at rotY 0 — grass sibling verified 2026-10-02;
  snow renamed to match, *assumed* same mesh. rotY 90 → E+N, 180 → S+E, 270 → W+S.
- `snow-tile-split-3way-E_N_W` (renamed) opens E, N, W at rotY 0 — grass sibling verified
  2026-09-15; *assumed* same mesh (Step 0 check 1). rotY 90 → S, E, N.
- `snow-tile-spawn-end-N` opens N at rotY 0 — grass sibling verified 2026-10-02; snow
  renamed in the same correction pass. rotY 90 → opens E.
- `snow-tile-end-round-N` opens N at rotY 0 — same provenance. rotY 270 → opens W.
- `snow-tile-river-bridge-E_W` (renamed): walkable deck E–W, water N–S at rotY 0 — grass
  sibling verified 2026-09-15; *assumed* same mesh (Step 0 check 1).
- `snow-tile-river-straight` is N–S at rotY 0 and unsuffixed — the validator ignores it
  (River group is not validated).
- `snow-tile.fbx` top surface y = 0.2 (bounds 0..0.2). Plateau top = `snow-tile` at y = 0
  plus a second `snow-tile` (or a path tile) at y = 0.2, surface at y = 0.4 — grass verified
  2026-10-02, snow bounds identical.
- `snow-tile-slope-rampN-nopath` (renamed): at rotY 0 the S edge is high (0.4) and the
  surface descends to 0.2 at N. Plateau face ramps face away from the interior: rotY 0 on
  the north face, 90 east, 180 south, 270 west — grass verified 2026-10-02; snow *assumed*
  (validator mesh check in section 10).
- `snow-tile-corner-outer-rampN_E-nopath` (renamed): convex corner, rotY 0 = NE corner (high
  point SW). NE 0 / SE 90 / SW 180 / NW 270 — grass verified 2026-10-02, user-confirmed;
  snow *assumed* (validator mesh check).
- `snow-tile-straight-slope-rampN-N_S` (renamed): path ramp open N and S, descends toward N
  at rotY 0 (S edge 0.4, N edge 0.2). rotY 270 → open E/W, descends toward W (E edge high);
  rotY 90 → open E/W, descends toward E (W edge high). Same profile as the face slope at the
  same rotation — grass verified 2026-10-02 and 2026-10-25 (Balanced Fork); snow *assumed*.
- A path ramp at y = 0 connects to a path tile stacked at y = 0.2 on a base tile; the
  validator links the 0.4 edge to the stacked tile — verified 2026-10-25.
- Square tower stack on a surface at height h: `tower-square-bottom-*` (0.5 tall) at y = h,
  `tower-square-top-c` (0.5 tall) at y = h + 0.5, weapon at y = h + 0.8 (top piece's centre
  is recessed; a weapon at bounds.max.y hovers) — verified 2026-10-25, user-confirmed.
- Full-tile decoration (`snow-tile-tree*`, `-rock`, `-hill`, `-crystal`) includes its own
  ground; placed at y = 0 directly, no base tile. `snow-wood-structure-high` (1×1×1, no
  ground) sits on a `snow-tile` base at y = 0.2.
- Grid pieces (path, plateau, river, fill, full-tile decoration, structures) only at rotY
  0/90/180/270 and scale 1. Only `snow-detail-*` props get free rotation and scale.
- Validator: `spawnNamePattern="spawn"`, `exitNamePattern="tile-end-round"` (not
  `end-round`, which also matches a spawn tile). Leave the six plateau base tiles out of the
  checked set (stacked tiles cause "ambiguous neighbors") — tools.md 2026-10-25.
- *Assumed*: weapons face local +Z (N) at rotY 0 (from `weapon-ballista` and
  `weapon-catapult` bounds extending further on one z side). Wrong facing is cosmetic only.

## Asset heights (from bounds, `unity_find_assets(includeSize=True)` 2026-10-25)

| Asset | size (x, y, z) | notes |
|---|---|---|
| `snow-tile`, all flat snow path tiles, `snow-tile-split-3way-E_N_W` | 1 × 0.20 × 1 | top at 0.2 |
| `snow-tile-slope-rampN-nopath`, `snow-tile-corner-outer-rampN_E-nopath`, `snow-tile-straight-slope-rampN-N_S` | 1 × 0.40 × 1 | high edge 0.4, low edge 0.2 |
| `snow-tile-river-straight` | 1 × 0.25 × 1 | |
| `snow-tile-river-bridge-E_W` | 1 × 0.30 × 1 | deck is the walkable surface |
| `snow-tile-tree`, `-tree-double`, `-tree-quad` | 1 × 0.96 × 1 | full-cell |
| `snow-tile-rock`, `snow-tile-hill` | 1 × 0.6145 × 1 | full-cell |
| `snow-tile-crystal` | 1 × 0.7518 × 1 | full-cell |
| `snow-wood-structure-high` | 1 × 1.0 × 1 | 1×1 footprint, no ground |
| `tower-square-bottom-a/b/c` | 1 × 0.50 × 1 | |
| `tower-square-top-c` | 1 × 0.50 × 1 | recessed centre |
| `weapon-ballista` | 0.66 × 0.50 × 0.78 | |
| `weapon-cannon` | 0.60 × 0.53 × 0.60 | |
| `weapon-turret` | 0.51 × 0.53 × 0.62 | |
| `weapon-catapult` | 0.60 × 0.46 × 0.84 | |
| `snow-detail-tree` / `-tree-large` | 0.35 × 0.53 × 0.35 / 0.5 × 0.76 × 0.5 | |
| `snow-detail-rocks` / `-rocks-large` | 0.60 × 0.18 × 0.61 / 0.89 × 0.41 × 0.86 | |
| `snow-detail-crystal` / `-crystal-large` | 0.25 × 0.43 × 0.29 / 0.89 × 0.55 × 0.86 | |
| `snow-detail-dirt` / `-dirt-large` | 0.70 × 0.27 × 0.71 / 0.85 × 0.41 × 0.78 | |

Ground tower stack: bottom at y = 0.2, top at 0.7, weapon at 1.0.
Plateau tower stack (surface 0.4): bottom at y = 0.4, top at 0.9, weapon at 1.2.
Props on ground fill: y = 0.2. Props on the plateau top: y = 0.4.

## Map

```
z13 Q  D  .  .  .  .  R  D  .  .  .  ~  .  .  D  Q 
z12 T  H  R  R  .  .  .  H  .  .  .  ~  .  .  H  T 
z11 S1 ─  ─  ┐  .  R  H  .  .  .  .  ~  .  .  C  H 
z10 R  H  .  │  R  .  .  .  .  C  R  ~  .  .  L  L 
z9  .  W1 .  │  C  .  .  .  .  .  .  ~  .  ┌  ─  E 
z8  .  .  .  │  H  c  s  s  s  c  .  ~  .  │  C  C 
z7  T  .  .  Y  ─  △  ╗  W2 p  s  C  ~  H  │  W4 R 
z6  .  R  .  │  R  s  ╚  ═  ═  ▽  ─  B  ─  ┘  .  H 
z5  .  .  H  │  .  c  s  s  s  c  W3 ~  R  .  .  . 
z4  H  .  .  │  .  .  .  .  .  .  .  ~  .  .  .  . 
z3  .  R  .  │  R  .  .  .  .  .  .  ~  T  .  .  . 
z2  .  .  T  │  .  .  H  .  .  T  .  ~  .  R  .  . 
z1  T  .  .  │  H  .  .  R  .  .  .  ~  H  .  R  T 
z0  Q  D  .  S2 .  .  .  .  R  .  .  ~  .  .  D  Q 
x   0  1  2  3  4  5  6  7  8  9  10 11 12 13 14 15
```

Legend: `S1` west spawn (opens E), `S2` south spawn (opens N), `E` exit (opens W), `Y`
merge 3-way (N, S, E), `─ │ ┘ └ ┐ ┌` ground path, `△` path ramp up (west face), `▽` path
ramp down (east face), `║ ═ ╝ ╚ ╗ ╔` path on the plateau top (y = 0.2 on a base tile), `B`
bridge, `~` river, `c` plateau convex corner, `s` plateau face slope, `p` plateau-top fill
(`snow-tile` at y = 0.2 on a base tile), `W1..W4` towers (W2 on plateau-top fill), `L`
landmark structure on a base tile, `Q/D/T` tree tiles (quad/double/single), `R` rock, `H`
hill, `C` crystal, `.` plain ground fill (`snow-tile`).

Cell accounting: 31 path (incl. 2 ramps, 4 plateau-top path cells, 1 bridge) +
12 plateau ring/slope cells + 2 plateau-top fill cells (one carries W2) +
13 river + 54 full-tile decoration + 2 landmark + 3 ground
tower cells + 107 plain fill = 224. The 6 plateau base tiles sit under
the 6 interior cells and are not separately counted.

## Hierarchy

Top-level empty GameObjects at scene root, all at (0,0,0): `Path`, `Plateau`, `River`,
`Ground`, `Decoration`, `Landmark`, `Towers`, `Props`, `Lights`. Existing `Main Camera` and
`Directional Light` stay at root. Build order: Step 0 renames → environment (section 9) →
Path + Plateau → validate (section 10) → River → Ground → Decoration → Landmark → Towers →
Props → Lights → camera → final screenshot.

## 1. Path (group `Path`) — 31 tiles, scale 1

"Opens" = world-space open edges after rotation. Tiles marked **top** sit at y = 0.2 on a
plateau base tile (section 2); all others at y = 0.

| # | Cell | Asset | Pos | RotY | Opens | Note |
|---|---|---|---|---|---|---|
| 1 | (0,11) | `Assets/Demo/Models/snow-tile-spawn-end-N.fbx` | (0,0,11) | 90 | E | spawn W |
| 2 | (1,11) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (1,0,11) | 90 | E,W |  |
| 3 | (2,11) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (2,0,11) | 90 | E,W |  |
| 4 | (3,11) | `Assets/Demo/Models/snow-tile-corner-square-N_W.fbx` | (3,0,11) | 270 | S,W |  |
| 5 | (3,10) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,10) | 0 | N,S |  |
| 6 | (3,9) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,9) | 0 | N,S |  |
| 7 | (3,8) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,8) | 0 | N,S |  |
| 8 | (3,7) | `Assets/Demo/Models/snow-tile-split-3way-E_N_W.fbx` | (3,0,7) | 90 | N,E,S | merge |
| 9 | (3,6) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,6) | 0 | N,S |  |
| 10 | (3,5) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,5) | 0 | N,S |  |
| 11 | (3,4) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,4) | 0 | N,S |  |
| 12 | (3,3) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,3) | 0 | N,S |  |
| 13 | (3,2) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,2) | 0 | N,S |  |
| 14 | (3,1) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (3,0,1) | 0 | N,S |  |
| 15 | (3,0) | `Assets/Demo/Models/snow-tile-spawn-end-N.fbx` | (3,0,0) | 0 | N | spawn S |
| 16 | (4,7) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (4,0,7) | 90 | E,W | neck chokepoint |
| 17 | (5,7) | `Assets/Demo/Models/snow-tile-straight-slope-rampN-N_S.fbx` | (5,0,7) | 270 | E,W (E edge 0.4, W edge 0.2) | ramp up, west face |
| 18 | (6,7) **top** | `Assets/Demo/Models/snow-tile-corner-square-N_W.fbx` | (6,0.2,7) | 270 | S,W | top |
| 19 | (6,6) **top** | `Assets/Demo/Models/snow-tile-corner-square-N_W.fbx` | (6,0.2,6) | 90 | N,E | top |
| 20 | (7,6) **top** | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (7,0.2,6) | 90 | E,W | top |
| 21 | (8,6) **top** | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (8,0.2,6) | 90 | E,W | top |
| 22 | (9,6) | `Assets/Demo/Models/snow-tile-straight-slope-rampN-N_S.fbx` | (9,0,6) | 90 | E,W (W edge 0.4, E edge 0.2) | ramp down, east face |
| 23 | (10,6) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (10,0,6) | 90 | E,W |  |
| 24 | (11,6) | `Assets/Demo/Models/snow-tile-river-bridge-E_W.fbx` | (11,0,6) | 0 | E,W | bridge chokepoint |
| 25 | (12,6) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (12,0,6) | 90 | E,W |  |
| 26 | (13,6) | `Assets/Demo/Models/snow-tile-corner-square-N_W.fbx` | (13,0,6) | 0 | N,W |  |
| 27 | (13,7) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (13,0,7) | 0 | N,S |  |
| 28 | (13,8) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (13,0,8) | 0 | N,S |  |
| 29 | (13,9) | `Assets/Demo/Models/snow-tile-corner-square-N_W.fbx` | (13,0,9) | 180 | E,S |  |
| 30 | (14,9) | `Assets/Demo/Models/snow-tile-straight-N_S.fbx` | (14,0,9) | 90 | E,W |  |
| 31 | (15,9) | `Assets/Demo/Models/snow-tile-end-round-N.fbx` | (15,0,9) | 270 | W | exit |

## 2. Plateau (group `Plateau`) — 12 ring tiles + 6 base tiles + 2 top-fill tiles, scale 1

Ring (all at y = 0). "Low edge(s)" = world-space direction(s) the surface descends toward.

| # | Cell | Asset | Pos | RotY | Low edge(s) | Note |
|---|---|---|---|---|---|---|
| 1 | (5,5) | `Assets/Demo/Models/snow-tile-corner-outer-rampN_E-nopath.fbx` | (5,0,5) | 180 | S,W | SW corner |
| 2 | (9,5) | `Assets/Demo/Models/snow-tile-corner-outer-rampN_E-nopath.fbx` | (9,0,5) | 90 | E,S | SE corner |
| 3 | (9,8) | `Assets/Demo/Models/snow-tile-corner-outer-rampN_E-nopath.fbx` | (9,0,8) | 0 | N,E | NE corner |
| 4 | (5,8) | `Assets/Demo/Models/snow-tile-corner-outer-rampN_E-nopath.fbx` | (5,0,8) | 270 | N,W | NW corner |
| 5 | (6,5) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (6,0,5) | 180 | S | south face |
| 6 | (7,5) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (7,0,5) | 180 | S | south face |
| 7 | (8,5) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (8,0,5) | 180 | S | south face |
| 8 | (6,8) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (6,0,8) | 0 | N | north face |
| 9 | (7,8) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (7,0,8) | 0 | N | north face |
| 10 | (8,8) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (8,0,8) | 0 | N | north face |
| 11 | (5,6) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (5,0,6) | 270 | W | west face |
| 12 | (9,7) | `Assets/Demo/Models/snow-tile-slope-rampN-nopath.fbx` | (9,0,7) | 90 | E | east face |

The two path ramps (5,7) and (9,6) complete the west and east faces; they are listed in
section 1.

Base tiles under every interior cell (needed so the stacked top tiles sit at 0.2..0.4):

| # | Cell | Asset | Pos | RotY |
|---|---|---|---|---|
| B1 | (6,6) | `Assets/Demo/Models/snow-tile.fbx` | (6,0,6) | 0 |
| B2 | (6,7) | `Assets/Demo/Models/snow-tile.fbx` | (6,0,7) | 0 |
| B3 | (7,6) | `Assets/Demo/Models/snow-tile.fbx` | (7,0,6) | 0 |
| B4 | (7,7) | `Assets/Demo/Models/snow-tile.fbx` | (7,0,7) | 0 |
| B5 | (8,6) | `Assets/Demo/Models/snow-tile.fbx` | (8,0,6) | 0 |
| B6 | (8,7) | `Assets/Demo/Models/snow-tile.fbx` | (8,0,7) | 0 |

Top-fill tiles (interior cells that are not path):

| # | Cell | Asset | Pos | RotY | Note |
|---|---|---|---|---|---|
| T1 | (7,7) | `Assets/Demo/Models/snow-tile.fbx` | (7,0.2,7) | 0 | tower W2 stands here |
| T2 | (8,7) | `Assets/Demo/Models/snow-tile.fbx` | (8,0.2,7) | 0 | summit crystal cluster |

## 3. River (group `River`) — 13 tiles, scale 1

All `Assets/Demo/Models/snow-tile-river-straight.fbx` at rotY 0 (water N–S), y = 0, at (11, 0, z) for
z = 0..5 and z = 7..13. The bridge at (11,6) is in the Path group. Not validated (unsuffixed).

## 4. Ground fill (group `Ground`) — 107 tiles, scale 1

`Assets/Demo/Models/snow-tile.fbx` at (x, 0, z), rotY 0, on every cell listed below (every cell not claimed
by sections 1–3 or 5–7):


- z = 13: x ∈ {2, 3, 4, 5, 8, 9, 10, 12, 13}
- z = 12: x ∈ {4, 5, 6, 8, 9, 10, 12, 13}
- z = 11: x ∈ {4, 7, 8, 9, 10, 12, 13}
- z = 10: x ∈ {2, 5, 6, 7, 8, 12, 13}
- z = 9: x ∈ {0, 2, 5, 6, 7, 8, 9, 10, 12}
- z = 8: x ∈ {0, 1, 2, 10, 12}
- z = 7: x ∈ {1, 2}
- z = 6: x ∈ {0, 2, 14}
- z = 5: x ∈ {0, 1, 4, 13, 14, 15}
- z = 4: x ∈ {1, 2, 4, 5, 6, 7, 8, 9, 10, 12, 13, 14, 15}
- z = 3: x ∈ {0, 2, 5, 6, 7, 8, 9, 10, 13, 14, 15}
- z = 2: x ∈ {0, 1, 4, 5, 7, 8, 10, 12, 14, 15}
- z = 1: x ∈ {1, 2, 5, 6, 8, 9, 10, 13}
- z = 0: x ∈ {2, 4, 5, 6, 7, 9, 10, 12, 13}

Ground tower cells (1,9), (10,5), (14,7) and landmark cells (14,10), (15,10) are **not** in
this list; their base tiles are placed with the tower/landmark (sections 6, 7).

## 5. Full-tile decoration (group `Decoration`) — 54 tiles, rotY 0, y = 0, scale 1

| # | Cell | Asset | Pos |
|---|---|---|---|
| 1 | (0,13) | `Assets/Demo/Models/snow-tile-tree-quad.fbx` | (0,0,13) |
| 2 | (1,13) | `Assets/Demo/Models/snow-tile-tree-double.fbx` | (1,0,13) |
| 3 | (0,12) | `Assets/Demo/Models/snow-tile-tree.fbx` | (0,0,12) |
| 4 | (1,12) | `Assets/Demo/Models/snow-tile-hill.fbx` | (1,0,12) |
| 5 | (2,12) | `Assets/Demo/Models/snow-tile-rock.fbx` | (2,0,12) |
| 6 | (3,12) | `Assets/Demo/Models/snow-tile-rock.fbx` | (3,0,12) |
| 7 | (0,10) | `Assets/Demo/Models/snow-tile-rock.fbx` | (0,0,10) |
| 8 | (1,10) | `Assets/Demo/Models/snow-tile-hill.fbx` | (1,0,10) |
| 9 | (6,13) | `Assets/Demo/Models/snow-tile-rock.fbx` | (6,0,13) |
| 10 | (7,13) | `Assets/Demo/Models/snow-tile-tree-double.fbx` | (7,0,13) |
| 11 | (7,12) | `Assets/Demo/Models/snow-tile-hill.fbx` | (7,0,12) |
| 12 | (9,10) | `Assets/Demo/Models/snow-tile-crystal.fbx` | (9,0,10) |
| 13 | (10,10) | `Assets/Demo/Models/snow-tile-rock.fbx` | (10,0,10) |
| 14 | (5,11) | `Assets/Demo/Models/snow-tile-rock.fbx` | (5,0,11) |
| 15 | (6,11) | `Assets/Demo/Models/snow-tile-hill.fbx` | (6,0,11) |
| 16 | (15,13) | `Assets/Demo/Models/snow-tile-tree-quad.fbx` | (15,0,13) |
| 17 | (14,13) | `Assets/Demo/Models/snow-tile-tree-double.fbx` | (14,0,13) |
| 18 | (15,12) | `Assets/Demo/Models/snow-tile-tree.fbx` | (15,0,12) |
| 19 | (14,12) | `Assets/Demo/Models/snow-tile-hill.fbx` | (14,0,12) |
| 20 | (14,11) | `Assets/Demo/Models/snow-tile-crystal.fbx` | (14,0,11) |
| 21 | (15,11) | `Assets/Demo/Models/snow-tile-hill.fbx` | (15,0,11) |
| 22 | (14,8) | `Assets/Demo/Models/snow-tile-crystal.fbx` | (14,0,8) |
| 23 | (15,8) | `Assets/Demo/Models/snow-tile-crystal.fbx` | (15,0,8) |
| 24 | (15,7) | `Assets/Demo/Models/snow-tile-rock.fbx` | (15,0,7) |
| 25 | (15,6) | `Assets/Demo/Models/snow-tile-hill.fbx` | (15,0,6) |
| 26 | (12,7) | `Assets/Demo/Models/snow-tile-hill.fbx` | (12,0,7) |
| 27 | (12,5) | `Assets/Demo/Models/snow-tile-rock.fbx` | (12,0,5) |
| 28 | (4,9) | `Assets/Demo/Models/snow-tile-crystal.fbx` | (4,0,9) |
| 29 | (4,10) | `Assets/Demo/Models/snow-tile-rock.fbx` | (4,0,10) |
| 30 | (0,7) | `Assets/Demo/Models/snow-tile-tree.fbx` | (0,0,7) |
| 31 | (1,6) | `Assets/Demo/Models/snow-tile-rock.fbx` | (1,0,6) |
| 32 | (0,4) | `Assets/Demo/Models/snow-tile-hill.fbx` | (0,0,4) |
| 33 | (1,3) | `Assets/Demo/Models/snow-tile-rock.fbx` | (1,0,3) |
| 34 | (2,2) | `Assets/Demo/Models/snow-tile-tree.fbx` | (2,0,2) |
| 35 | (2,5) | `Assets/Demo/Models/snow-tile-hill.fbx` | (2,0,5) |
| 36 | (4,6) | `Assets/Demo/Models/snow-tile-rock.fbx` | (4,0,6) |
| 37 | (4,8) | `Assets/Demo/Models/snow-tile-hill.fbx` | (4,0,8) |
| 38 | (4,3) | `Assets/Demo/Models/snow-tile-rock.fbx` | (4,0,3) |
| 39 | (4,1) | `Assets/Demo/Models/snow-tile-hill.fbx` | (4,0,1) |
| 40 | (6,2) | `Assets/Demo/Models/snow-tile-hill.fbx` | (6,0,2) |
| 41 | (7,1) | `Assets/Demo/Models/snow-tile-rock.fbx` | (7,0,1) |
| 42 | (8,0) | `Assets/Demo/Models/snow-tile-rock.fbx` | (8,0,0) |
| 43 | (9,2) | `Assets/Demo/Models/snow-tile-tree.fbx` | (9,0,2) |
| 44 | (10,7) | `Assets/Demo/Models/snow-tile-crystal.fbx` | (10,0,7) |
| 45 | (15,0) | `Assets/Demo/Models/snow-tile-tree-quad.fbx` | (15,0,0) |
| 46 | (14,0) | `Assets/Demo/Models/snow-tile-tree-double.fbx` | (14,0,0) |
| 47 | (15,1) | `Assets/Demo/Models/snow-tile-tree.fbx` | (15,0,1) |
| 48 | (14,1) | `Assets/Demo/Models/snow-tile-rock.fbx` | (14,0,1) |
| 49 | (13,2) | `Assets/Demo/Models/snow-tile-rock.fbx` | (13,0,2) |
| 50 | (12,1) | `Assets/Demo/Models/snow-tile-hill.fbx` | (12,0,1) |
| 51 | (12,3) | `Assets/Demo/Models/snow-tile-tree.fbx` | (12,0,3) |
| 52 | (0,0) | `Assets/Demo/Models/snow-tile-tree-quad.fbx` | (0,0,0) |
| 53 | (1,0) | `Assets/Demo/Models/snow-tile-tree-double.fbx` | (1,0,0) |
| 54 | (0,1) | `Assets/Demo/Models/snow-tile-tree.fbx` | (0,0,1) |

## 6. Towers (group `Towers`) — 4 towers, 3 pieces each (+ base tile on ground cells)

| Tower | Cell | Base tile | Bottom | Top | Weapon |
|---|---|---|---|---|---|
| W1 | (1,9) | `snow-tile` at (1,0,9) rot 0 | `Assets/Demo/Models/tower-square-bottom-a.fbx` at (1,0.2,9) rot 0 | `Assets/Demo/Models/tower-square-top-c.fbx` at (1,0.7,9) rot 0 | `Assets/Demo/Models/weapon-ballista.fbx` at (1,1.0,9) rot (0,90,0) |
| W2 | (7,7) | plateau top-fill T1 (section 2) | `Assets/Demo/Models/tower-square-bottom-b.fbx` at (7,0.4,7) rot 0 | `Assets/Demo/Models/tower-square-top-c.fbx` at (7,0.9,7) rot 0 | `Assets/Demo/Models/weapon-cannon.fbx` at (7,1.2,7) rot (0,270,0) |
| W3 | (10,5) | `snow-tile` at (10,0,5) rot 0 | `Assets/Demo/Models/tower-square-bottom-c.fbx` at (10,0.2,5) rot 0 | `Assets/Demo/Models/tower-square-top-c.fbx` at (10,0.7,5) rot 0 | `Assets/Demo/Models/weapon-turret.fbx` at (10,1.0,5) rot (0,0,0) |
| W4 | (14,7) | `snow-tile` at (14,0,7) rot 0 | `Assets/Demo/Models/tower-square-bottom-a.fbx` at (14,0.2,7) rot 0 | `Assets/Demo/Models/tower-square-top-c.fbx` at (14,0.7,7) rot 0 | `Assets/Demo/Models/weapon-catapult.fbx` at (14,1.0,7) rot (0,270,0) |

All pieces scale 1. Weapon facing: W1 east toward the x = 3 column, W2 west toward the
up-ramp, W3 north toward the bridge approach, W4 west toward the x = 13 run.

## 7. Landmark (group `Landmark`)

| # | Cell | Asset | Pos | RotY |
|---|---|---|---|---|
| 1 | (14,10) | `Assets/Demo/Models/snow-tile.fbx` | (14,0,10) | 0 |
| 2 | (14,10) | `Assets/Demo/Models/snow-wood-structure-high.fbx` | (14,0.2,10) | 0 |
| 3 | (15,10) | `Assets/Demo/Models/snow-tile.fbx` | (15,0,10) | 0 |
| 4 | (15,10) | `Assets/Demo/Models/snow-wood-structure-high.fbx` | (15,0.2,10) | 180 |

The crystal tiles (14,8), (15,8), (14,11) and hill (15,11) that frame it are in section 5.

## 8. Props (group `Props`) — 41 `snow-detail-*` pieces, free rotation and uniform scale

| Cluster | Asset | Pos | RotY | Scale |
|---|---|---|---|---|
| P1 north-west treeline | `Assets/Demo/Models/snow-detail-tree-large.fbx` | (2.3,0.2,13.2) | 20 | 1.2 |
| P1 north-west treeline | `Assets/Demo/Models/snow-detail-tree.fbx` | (3.1,0.2,13.3) | 140 | 0.9 |
| P1 north-west treeline | `Assets/Demo/Models/snow-detail-rocks.fbx` | (4.2,0.2,12.3) | 65 | 1.0 |
| P1 north-west treeline | `Assets/Demo/Models/snow-detail-tree.fbx` | (3.7,0.2,13.4) | 300 | 0.8 |
| P2 summit crystals (plateau top, surface 0.4) | `Assets/Demo/Models/snow-detail-crystal-large.fbx` | (8.0,0.4,7.1) | 30 | 0.9 |
| P2 summit crystals (plateau top, surface 0.4) | `Assets/Demo/Models/snow-detail-crystal.fbx` | (8.35,0.4,6.7) | 200 | 1.3 |
| P2 summit crystals (plateau top, surface 0.4) | `Assets/Demo/Models/snow-detail-rocks.fbx` | (7.8,0.4,7.35) | 110 | 0.8 |
| P3 south bridgehead | `Assets/Demo/Models/snow-detail-rocks-large.fbx` | (10.1,0.2,3.9) | 15 | 1.0 |
| P3 south bridgehead | `Assets/Demo/Models/snow-detail-tree.fbx` | (9.7,0.2,4.3) | 250 | 1.1 |
| P3 south bridgehead | `Assets/Demo/Models/snow-detail-rocks.fbx` | (10.3,0.2,3.2) | 80 | 0.8 |
| P3 south bridgehead | `Assets/Demo/Models/snow-detail-dirt.fbx` | (9.8,0.2,3.5) | 0 | 1.2 |
| P4 far-bank grove | `Assets/Demo/Models/snow-detail-tree-large.fbx` | (12.2,0.2,10.8) | 45 | 1.3 |
| P4 far-bank grove | `Assets/Demo/Models/snow-detail-tree.fbx` | (12.8,0.2,11.3) | 160 | 0.9 |
| P4 far-bank grove | `Assets/Demo/Models/snow-detail-rocks.fbx` | (12.4,0.2,10.1) | 300 | 1.0 |
| P4 far-bank grove | `Assets/Demo/Models/snow-detail-crystal.fbx` | (13.2,0.2,11.1) | 90 | 1.2 |
| P4 far-bank grove | `Assets/Demo/Models/snow-detail-tree.fbx` | (13.3,0.2,10.4) | 20 | 0.8 |
| P5 south-west scree | `Assets/Demo/Models/snow-detail-rocks-large.fbx` | (1.3,0.2,5.1) | 70 | 1.1 |
| P5 south-west scree | `Assets/Demo/Models/snow-detail-tree.fbx` | (1.8,0.2,4.2) | 200 | 1.0 |
| P5 south-west scree | `Assets/Demo/Models/snow-detail-dirt-large.fbx` | (2.2,0.2,4.1) | 0 | 0.9 |
| P5 south-west scree | `Assets/Demo/Models/snow-detail-crystal.fbx` | (0.3,0.2,5.4) | 330 | 0.8 |
| P6 south copse | `Assets/Demo/Models/snow-detail-tree-large.fbx` | (5.2,0.2,1.3) | 10 | 1.1 |
| P6 south copse | `Assets/Demo/Models/snow-detail-tree.fbx` | (5.3,0.2,2.2) | 95 | 0.85 |
| P6 south copse | `Assets/Demo/Models/snow-detail-rocks.fbx` | (6.2,0.2,1.2) | 180 | 1.0 |
| P6 south copse | `Assets/Demo/Models/snow-detail-dirt.fbx` | (4.8,0.2,2.3) | 40 | 1.3 |
| P7 north of plateau | `Assets/Demo/Models/snow-detail-rocks-large.fbx` | (7.4,0.2,9.6) | 120 | 1.0 |
| P7 north of plateau | `Assets/Demo/Models/snow-detail-tree.fbx` | (8.1,0.2,10.2) | 30 | 1.2 |
| P7 north of plateau | `Assets/Demo/Models/snow-detail-crystal.fbx` | (7.8,0.2,9.2) | 260 | 1.0 |
| P7 north of plateau | `Assets/Demo/Models/snow-detail-tree.fbx` | (6.9,0.2,10.3) | 190 | 0.8 |
| P8 south-east bank | `Assets/Demo/Models/snow-detail-tree-large.fbx` | (13.9,0.2,3.7) | 75 | 1.0 |
| P8 south-east bank | `Assets/Demo/Models/snow-detail-rocks.fbx` | (13.2,0.2,4.2) | 320 | 1.3 |
| P8 south-east bank | `Assets/Demo/Models/snow-detail-tree.fbx` | (14.3,0.2,4.4) | 15 | 0.9 |
| P8 south-east bank | `Assets/Demo/Models/snow-detail-dirt.fbx` | (13.5,0.2,3.3) | 0 | 1.0 |
| P9 west spawn marker | `Assets/Demo/Models/snow-detail-crystal.fbx` | (2.2,0.2,10.3) | 45 | 1.2 |
| P9 west spawn marker | `Assets/Demo/Models/snow-detail-rocks.fbx` | (2.3,0.2,9.7) | 200 | 0.9 |
| P9 west spawn marker | `Assets/Demo/Models/snow-detail-crystal.fbx` | (1.8,0.2,10.4) | 300 | 0.8 |
| P10 south spawn marker | `Assets/Demo/Models/snow-detail-rocks-large.fbx` | (2.1,0.2,0.3) | 50 | 0.9 |
| P10 south spawn marker | `Assets/Demo/Models/snow-detail-crystal.fbx` | (2.3,0.2,1.2) | 150 | 1.1 |
| P10 south spawn marker | `Assets/Demo/Models/snow-detail-dirt.fbx` | (1.7,0.2,1.0) | 0 | 1.0 |
| P11 north-east backdrop | `Assets/Demo/Models/snow-detail-tree-large.fbx` | (13.3,0.2,12.8) | 230 | 1.25 |
| P11 north-east backdrop | `Assets/Demo/Models/snow-detail-rocks.fbx` | (12.7,0.2,12.3) | 10 | 1.0 |
| P11 north-east backdrop | `Assets/Demo/Models/snow-detail-tree.fbx` | (13.4,0.2,12.1) | 100 | 0.9 |

Every prop position rounds to a plain fill cell, except cluster P2 which sits on plateau
top-fill T2 at (8,7) (surface 0.4). No prop touches a path cell.

## 9. Environment, lights, camera (group `Lights` for the new lights)

Environment (`unity_set_environment`, do this first):

```
ambientMode="Trilight"
ambientSkyColor     = {r:0.62, g:0.72, b:0.88, a:1}
ambientEquatorColor = {r:0.46, g:0.52, b:0.62, a:1}
ambientGroundColor  = {r:0.18, g:0.20, b:0.28, a:1}
fogEnabled=True, fogMode="Exponential", fogDensity=0.03
fogColor            = {r:0.76, g:0.82, b:0.92, a:1}
```

Directional lights:

| Object | Action | Rotation (x,y,z) | Color (r,g,b) | Intensity | Shadows |
|---|---|---|---|---|---|
| `Directional Light` (existing, key) | set transform + Light props | (28, 45, 0) | (1.0, 0.86, 0.72) | 1.25 | Soft |
| `Fill Light` (new, `UnityEngine.Light`, type Directional) | create at (0,0,0) | (45, 225, 0) | (0.62, 0.72, 1.0) | 0.35 | None |

Key at rotY 45 travels toward +X/+Z, i.e. the sun sits in the south-west and lights the
plateau's south and west faces. Fill comes from the north-east.

Point lights (new GameObjects with `UnityEngine.Light`, type Point, rotation (0,0,0)):

| Object | Pos | Color (r,g,b) | Intensity | Range |
|---|---|---|---|---|
| `Landmark Light` | (14.5, 1.3, 9.6) | (1.0, 0.62, 0.30) | 3.0 | 5.0 |
| `Exit Crystal Light` | (14.5, 0.7, 8.0) | (0.40, 0.90, 1.0) | 1.5 | 3.0 |
| `Spawn W Light` | (0.5, 0.8, 11.0) | (0.55, 0.75, 1.0) | 1.6 | 3.5 |
| `Spawn S Light` | (3.0, 0.8, 0.5) | (0.55, 0.75, 1.0) | 1.6 | 3.5 |
| `Bridge Crystal Light` | (10.0, 0.7, 7.0) | (0.40, 0.90, 1.0) | 1.2 | 3.0 |
| `Summit Light` | (8.0, 0.9, 7.0) | (0.40, 0.90, 1.0) | 1.2 | 3.0 |
| `West Crystal Light` | (4.0, 0.7, 9.0) | (0.40, 0.90, 1.0) | 1.0 | 2.5 |

Camera (`Main Camera`, existing): position (−1.5, 11.5, −2.5), rotation (40, 42, 0), field
of view 50. This looks at roughly (7.4, 0.3, 7.3), the centre of the grid, from the
south-west with the sun behind the camera. Restore these values after the Step 0 check.

## 10. Validation

After Path and Plateau are placed (before anything else):

```
unity_validate_path(instanceIds=[all Path tiles + all Plateau ring tiles + top-fill T1, T2],
                    spawnNamePattern="spawn", exitNamePattern="tile-end-round")
```

Exclude the six plateau base tiles B1–B6 (stacked-tile ambiguity, tools.md). Expected:
`passed: true`; warnings only for ring edges facing cells outside the set (ground/decoration)
and for the bridge's N/S edges facing river tiles. Any `ramp edge ... not lower than the
tile centre` failure means a snow slope mesh differs from its grass sibling — see Step 0.
Re-run after any correction. Running the validator on `Props` is expected to fail on
rotation/scale (intended for `detail-*`), and that is not a defect.

## 11. Memory updates after the build (`docs/memory/kits/Assets__Demo__Models.md`)

- Record the six renames and, for each, whether Step 0's check confirmed the orientation
  (promote the *assumed* bullets to *verified* with the date, or correct them).
- Note that `snow-tile-spawn-end-round-S` and `snow-tile-end-S` still carry the
  pre-correction `S` label and were not used.
- Add any new validator behaviour to `docs/memory/tools.md`.

## Deviations

- Step 0 results: all six renames applied with `git mv` (staged, not committed). The top-down
  check confirmed `snow-tile-straight-N_S` (N–S), `snow-tile-split-3way-E_N_W` (closed S),
  `snow-tile-river-bridge-E_W` (water N–S, deck E–W) and `snow-tile-corner-square-N_W`
  (closed E and S). The validator's mesh checks passed for every snow ramp and corner on the
  first run, so no slope was renamed or rotated.
- `Main Camera`: clearFlags set to SolidColor with backgroundColor (0.76, 0.82, 0.92), the fog
  colour — not in the spec. Without a skybox the game view rendered a flat grey background that
  spoiled the portfolio screenshot. Cosmetic only.
- `Assets/Materials/_refresh.mat` was created to force the asset refresh after the renames and
  left in place (harmless, untracked).
- No tile was moved, rotated or replaced after placement.
