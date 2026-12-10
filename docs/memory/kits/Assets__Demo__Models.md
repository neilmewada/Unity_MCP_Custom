---
kit: Assets/Demo/Models
updated: 2026-10-25
---

# Demo tower-defence tile kit

One bullet per fact: what is true at rotY 0, how it was verified, when. "Assumed" means nobody has checked it — treat as a hypothesis and verify before relying on it.

## Conventions
- Trailing suffix = open/walkable edges at rotY 0 (`tile-corner-square-N_W` opens N and W). `-nopath` = no walkable edge. Legend: local +Z = N, +X = E, −Z = S, −X = W — verified 2026-09-15, eye-check
- Unity +Y rotation is clockwise from above: N→E→S→W per 90° step — verified 2026-09-15, eye-check
- Suffix letters are attached with `-` or `_` directly to the base name; parse the trailing run of N/E/S/W tokens, never split on `_` — verified 2026-09-14
- A suffix is a claim about the mesh, not derived from it. Three families shipped 180° wrong and the validator passed — verified 2026-09-15, eye-check
- Grid tiles (path, fill, full-tile decoration) are only ever at rotY 0/90/180/270 and scale (1,1,1); any other value breaks the seam — verified 2026-09-16, screenshot
- Elevation tiles carry a `ramp<dirs>` token (directions the surface descends toward at rotY 0) placed before the terminal token so the path parser ignores it: `tile-slope-rampN-nopath` — verified 2026-10-02

## Path tiles
- All straight tiles are N–S at rotY 0 (`tile-straight-N_S`, wide, river, and snow variants) — verified 2026-09-14, user-confirmed
- `tile-corner-square-N_W` opens N and W — verified 2026-09-15 and re-confirmed 2026-10-02, eye-check
- `tile-end-round-N` opens N; `tile-spawn-end-N` and `tile-spawn-end-round-N` open N — verified 2026-09-15 and 2026-10-02, eye-check
- `tile-split-3way-E_N_W` correct as named — verified 2026-09-15, eye-check
- Snow counterparts of the three corrected families were renamed to match. `snow-tile-corner-square-N_W` opens N and W; `snow-tile-end-round-N` and `snow-tile-spawn-end-N` open N — verified 2026-10-25, top-down screenshot (corner) and validator pass on the Frozen Confluence path (ends)
- `snow-tile-straight-N_S` (renamed from `snow-tile-straight` 2026-10-25): N–S at rotY 0 — verified 2026-10-25, top-down screenshot
- `snow-tile-split-3way-E_N_W` (renamed from `snow-tile-split` 2026-10-25): opens E, N, W; closed S — verified 2026-10-25, top-down screenshot and validator (rotY 90 → N, E, S on a merge)
- `snow-tile-spawn-end-round-S` and `snow-tile-end-S` still carry the pre-correction `S` label and have not been checked; by analogy with every other snow end tile they probably open N. Verify before use

## River
- `tile-river-corner-N_W`: water exits N and W — verified 2026-09-15, top-down screenshot
- `tile-river-bridge-E_W`: walkable deck E–W, water N–S; rotate 90 for a N–S path over an E–W river — verified 2026-09-15
- `tile-river-straight` is N–S but unsuffixed, so the validator reports "mismatched connection" against a suffixed river corner — expected noise, not a placement bug — verified 2026-09-15
- `snow-tile-river-bridge-E_W` (renamed from `snow-tile-river-bridge` 2026-10-25): walkable deck E–W, water N–S at rotY 0, same as the grass bridge — verified 2026-10-25, top-down screenshot and validator
- `snow-tile-river-straight` is N–S at rotY 0 and unsuffixed; keep it in its own River group so the validator never sees it — verified 2026-10-25
- `snow-tile-river-corner` has no suffix — gap

## Ground and fill
- `tile.fbx` top surface y=0.2, same as path tiles — use for all buildable/empty fill — verified 2026-09-16, screenshot
- `tile-dirt` top y=0.1 — seams visibly against path; only for deliberate accents — verified 2026-09-16, screenshot

## Elevation
- `tile-slope-rampN-nopath`: high wall (y=0.4) on S, descends to 0.2 at N. Bounds y 0..0.4 — verified 2026-10-02, eye-check
- Plateau top = two stacked `tile.fbx` (second at y=0.2) for a surface at y=0.4 — verified 2026-10-02
- Plateau slopes: every ramp edge faces away from the interior, so `tile-slope-rampN-nopath` goes at rotY 0 on the north face, 90 east, 180 south, 270 west — verified 2026-10-02, validator on a 6×4 plateau
- `tile-corner-outer-rampN_E-nopath`: convex NE corner piece at rotY 0 — ramps toward N and E, high point SW. Plateau rotations NE 0 / SE 90 / SW 180 / NW 270 — verified 2026-10-02, user-confirmed in a real plateau
- `tile-corner-inner-rampN_E-nopath`: concave corner — **assumed** same frame as the outer corner; two screenshot readings disagreed. Verify in an L-shaped plateau before relying on it
- `tile-straight-slope-rampN-N_S`: path open N and S, descends toward N — verified 2026-10-02, user-confirmed
- A path over a plateau: `tile-straight-slope-rampN-N_S` at y=0 (rot 180 climbing N, rot 0 descending N) connects to `tile-straight-N_S` stacked at y=0.2 on a `tile.fbx` base; the validator links the ramp's 0.4 edge to the stacked tile and passes — verified 2026-10-25, validator on the Balanced Fork 4×4 plateau
- Do not read a convex corner's orientation from a screenshot of a lone tile; both attempts were 90° off. Place it in a plateau and run the validator — verified 2026-10-02
- Snow elevation tiles share the grass frame exactly: `snow-tile-slope-rampN-nopath` (renamed from `snow-tile-slope`), `snow-tile-corner-outer-rampN_E-nopath` (from `snow-tile-corner-outer-nopath`) and `snow-tile-straight-slope-rampN-N_S` (from `snow-tile-straight-slope`) all passed the validator's mesh-based ramp and seam checks on a 5×4 plateau with two path ramps, using the grass rotation rules above — verified 2026-10-25, validator
- `snow-tile-corner-inner-nopath` has no ramp token — gap (and the grass inner corner is still *assumed*)

## Props and towers
- Square tower stack on a `tile.fbx` cell: `tower-square-bottom-*` (0.5 tall) at y=0.2, `tower-square-top-c` at y=0.7. The top piece's bounds.max.y is 1.2 but its centre is recessed — mount the weapon at y=1.0, not 1.2, or it hovers — verified 2026-10-25, user-confirmed
- Weapon seating cannot be judged from an oblique game-view screenshot; a 0.2 hover looked correct. Use the recessed-top rule above, or ask the user — verified 2026-10-25
- `tower-round-crystals` has internally rotated/scaled sub-meshes; the validator's rotation/scale sweep flags it even when the root transform is correct — verified 2026-10-02
- `snow-wood-structure-high` is 1×1×1 with no ground of its own (bounds min y = 0); place it on a `snow-tile` base at y = 0.2, like `wood-structure` — verified 2026-10-25, bounds
- Snow decoration tiles (`snow-tile-tree*` 0.96, `snow-tile-rock`/`-hill` 0.6145, `snow-tile-crystal` 0.7518) have the same heights as their grass siblings and include their own ground — verified 2026-10-25, bounds

## Gaps (no suffix yet)
- wide-split, transition variants, `tile-river-slope*`, `tile-straight-slope-large`, river-waterfall, `snow-tile-straight-slope-large`, `snow-tile-river-slope*`, `snow-tile-river-corner`, `snow-tile-crossing`, `snow-tile-wide-*` — as of 2026-10-25

## Cheap orientation check
- Batch-instantiate suspect tiles at rotY 0 in a row at z=20; Main Camera at (4,8,20) rot (90,0,0); `unity_screenshot(view="game")`. Image top = N, right = E. Destroy and restore camera after — works for path tiles; unreliable for convex corners (see Elevation)
