---
kit: Assets/Demo/Models
updated: 2026-10-16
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
- Snow counterparts of the three corrected families were renamed to match — assumed same mesh, not independently verified

## River
- `tile-river-corner-N_W`: water exits N and W — verified 2026-09-15, top-down screenshot
- `tile-river-bridge-E_W`: walkable deck E–W, water N–S; rotate 90 for a N–S path over an E–W river — verified 2026-09-15
- `tile-river-straight` is N–S but unsuffixed, so the validator reports "mismatched connection" against a suffixed river corner — expected noise, not a placement bug — verified 2026-09-15
- `snow-tile-river-corner`, `snow-tile-river-bridge` have no suffix — gap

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
- Do not read a convex corner's orientation from a screenshot of a lone tile; both attempts were 90° off. Place it in a plateau and run the validator — verified 2026-10-02

## Props and towers
- `tower-round-crystals` has internally rotated/scaled sub-meshes; the validator's rotation/scale sweep flags it even when the root transform is correct — verified 2026-10-02

## Gaps (no suffix yet)
- wide-split, transition variants, `tile-river-slope*`, `tile-straight-slope-large`, river-waterfall, all `snow-tile-*-slope` — as of 2026-10-16

## Cheap orientation check
- Batch-instantiate suspect tiles at rotY 0 in a row at z=20; Main Camera at (4,8,20) rot (90,0,0); `unity_screenshot(view="game")`. Image top = N, right = E. Destroy and restore camera after — works for path tiles; unreliable for convex corners (see Elevation)
