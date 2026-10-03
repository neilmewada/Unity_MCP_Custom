# Unity MCP — Claude Level Design Guide

## Project Overview
This is a Unity project with an MCP server bridge. Claude has direct access to the Unity Editor via MCP tools to assist with level design, scene setup, and GameObject management.

---

## Core Workflow Rules

### Plan Before You Build
Always reason through the full layout in text **before** making any tool calls:
1. State the overall structure — grid size, zones, focal points, player flow
2. Calculate all positions mathematically from known bounds
3. Execute in as few tool calls as possible — prefer `unity_batch_instantiate` over repeated single placements

Never improvise placement as you go. A bad plan executed fast is better than no plan.

### Use Bounds for All Placement Math
Always call `unity_find_assets(includeSize=True)` before placing tileable assets. Use the returned `bounds` to calculate every position — never guess tile sizes.

```
next_position.x = current_position.x + bounds.size.x
```

When stacking vertically: `position.y = bounds.max.y` of the object below.

### Minimize Tool Calls
- Use `unity_batch_instantiate` for any placement of 2+ objects
- Use `unity_set_component_property` with `properties` dict (multi-mode) over single-property calls
- Use `unity_find_assets(pathsOnly=True)` when browsing — never dump a full asset list into context
- Read bounds once, reuse them for the entire placement pass

### Screenshots — Use Sparingly
Only take a screenshot:
- At the very start, to understand the current scene state, but ONLY if the scene has 3D objects present. There is no point in taking screenshot of an empty scene.
- At the very end, to verify the final result (visual/artistic check — lighting, materials, composition).

Do not screenshot between every step. Reason spatially from bounds and transforms instead.

**Screenshots are not how you verify tile-path connectivity.** For any level with a path tile
group, use `unity_validate_path` instead — it returns structured pass/fail data and is the
authoritative check for whether the path is actually connected. A screenshot cannot reliably show
whether two tiles' edges truly match; the validator can. See "Tile Naming & Rotation Convention"
and "Path Validation" below.

---

## Tile Naming & Rotation Convention

Tile prefabs in this project (and the demo tile kit specifically) encode their walkable/open
edges **at rotation Y=0** as a trailing suffix on the filename, e.g. `tile-corner-square-N_W`
(open on N and W when unrotated), `tile-end-round-N` (open on N only), `tile-straight-N_S`,
`_nopath` (no walkable opening — solid ground/decoration). Legend: local `+Z = N`, `+X = E`,
`-Z = S`, `-X = W` at rotation 0.

- **The suffix is a claim, not something derived from the mesh.** Nothing checks it against the
  actual geometry automatically — if you're not certain a tile's suffix is correct, verify it
  visually (isolate the tile at rotation 0, screenshot close-up) before trusting it. A previous
  session shipped `tile-corner-square-S_E`, `tile-end-round-S`, and `tile-spawn-end-S` — all
  three were wrong by exactly 180°, and the validator could not catch this on its own because
  every instance was consistently wrong, which is self-consistent even though it's false. The
  corrected names (`-N_W`, `-N`, `-N` respectively) are what's in the project now.
- **Unity's +Y rotation is clockwise when viewed from above** (`Quaternion.Euler(0,90,0) *
  Vector3.forward == Vector3.right`, i.e. N→E→S→W→N per 90° step). Compute rotations with this
  cycle, not the reverse.
- **Grid/base tiles must never be rotated off a 90° step, and must never be scaled away from
  (1,1,1).** This applies to every tile with its own square footprint — path tiles, ground fill
  (`tile.fbx`), and full-tile decoration (`tile-tree*`, `tile-hill`, `tile-rock`, `tile-crystal`,
  etc.) — because a non-90° rotation or a non-unit scale breaks the grid seam with neighbors even
  when the tile isn't part of the path. The "±5–15° organic variation" and "mix scale variants"
  guidance under Scale & Variation below applies only to small standalone decorative props that
  are *not* full grid tiles — not to anything in this list.
- **Elevation tiles carry a `ramp<dirs>` token** naming the direction(s) their surface
  descends toward at rotation 0, placed *before* the terminal token so the path parser never
  mistakes it for a path edge: `tile-slope-rampN-nopath` (low edge N, high edge S),
  `tile-corner-outer-rampN_E-nopath` (convex corner, the NE piece of a plateau at rot 0: ramps
  N and E, high point SW), `tile-corner-inner-rampN_E-nopath` (concave corner — **assumed by
  symmetry with the outer corner, not yet verified**; confirm in an L-shaped plateau before
  relying on it), `tile-straight-slope-rampN-N_S` (path open N and S, descends toward N).
  Rotate the letters with the same clockwise N→E→S→W cycle as path edges. Placement rule for a
  raised plateau: every ramp edge must face away from the plateau interior, so a 6x4 plateau
  uses slopes at 0 (north face), 90 (east), 180 (south), 270 (west) and outer corners at
  NE 0, SE 90, SW 180, NW 270. Plateau top = two stacked `tile.fbx` (second at y=0.2) for a
  surface at y=0.4. Unlike path suffixes, the validator checks ramp tokens against the actual
  mesh (see Path Validation), so a wrong rotation here *is* caught. Do not read a corner's
  orientation from screenshots of a lone tile — both previous attempts were 90° off; place it
  in a real plateau or trust the validator.
- **Buildable/empty ground filler should use `tile.fbx`, not `tile-dirt`.** `tile.fbx`'s top
  surface sits at the same height as path tiles (y=0.2); `tile-dirt` sits lower (y=0.1) and
  creates a visible sunken seam against the path. Reserve `tile-dirt` (and `tile-hill`/
  `tile-rock`) for deliberate terrain-variation accents, not the default fill.

### Path Validation

After placing path tiles (and after any correction), call `unity_validate_path` on the path
group and confirm `passed: true` before moving on to towers/props:

```
unity_validate_path(groupInstanceId=<path_group_id>, exitNamePattern="end-round")
```

- Check the actual asset names in use before picking `spawnNamePattern`/`exitNamePattern` —
  defaults are `"spawn"`/`"spawn-end"`, but this kit also has a plain `"end"`/`"end-round"`
  convention, and a mismatch here can misclassify a spawn tile as an exit (or vice versa) since
  `"spawn-end"` itself contains `"end"`.
- The validator also flags non-90° rotation and non-1:1:1 scale on *any* tile with geometry in
  the checked group, not just ones with a recognized path suffix — so pointing it at a
  ground/prop group is a legitimate way to catch stray rotation/scale mistakes there too, though
  it won't check their adjacency (no edges declared).
- **Elevation tiles (`ramp<dirs>` token) are checked against their mesh**, not just their name.
  Two checks: (1) each declared ramp edge must really be a low side of the mesh — this catches a
  *mislabelled asset* (a wrong suffix), and because the mesh rotates with the tile it passes at
  any rotation of a correctly named one; (2) the visible surface must be continuous across every
  seam with a touching tile — this is what catches a *wrong rotation* ("height seam mismatch",
  reported from both sides with the heights). After placing a plateau, run `unity_validate_path`
  on it and confirm `passed: true`. Edges
  that touch nothing in the checked set are reported as warnings — validate the plateau
  together with its surrounding ground (one parent group, or `instanceIds`) to cover every seam.
- Kit prefabs with internally rotated/scaled sub-meshes (e.g. `tower-round-crystals`) trip the
  rotation/scale sweep when a group containing them is validated; check the placed root's own
  transform before treating that as a placement error.

---

## Level Design Principles

### Layout & Composition
- **Never use a perfect uniform grid.** Offset every 2nd row by half a tile, add subtle rotation variation (±5–15°) to organic props (small standalone decorative props only — never grid/base tiles, see "Tile Naming & Rotation Convention")
- **Every level needs a focal point** — one dominant structure, light source, or landmark the player's eye is drawn to immediately
- **Zone your layout** — safe areas, traversal areas, challenge areas. Each zone should feel distinct
- **Create natural flow** — place objects so they guide the player forward without explicit signage
- **Rule of thirds** — avoid centering everything. Offset key objects to 1/3 or 2/3 of the play space
- **Mix open and tight spaces** — alternating wide and narrow areas creates pacing rhythm

### Scale & Variation
- **These rules are for small standalone decorative props only — never for grid/base tiles**
  (see "Tile Naming & Rotation Convention" above). A grid tile at a non-90° rotation or a
  non-1.0 scale is a bug, not variety.
- **Never place the same prop at the same scale twice in a row.** Mix at least 3 scale variants (e.g. 0.8, 1.0, 1.3)
- **Use large objects to anchor, small objects to detail.** Every scene needs both
- **Add elevation.** Flat scenes feel dead — introduce height variation even if subtle (±0.2–0.5 units for props, more for terrain)
- **Cluster props in groups of 3–5,** not evenly spaced singles. Odd numbers look more natural than even

### Lighting
- **Always establish a key light direction first.** One strong directional light defines the scene mood
- **Add at least one fill light** — opposite side, lower intensity, cooler colour, to prevent pure black shadows
- **Use colour to establish mood:**
  - Warm (orange/yellow) = safe, welcoming, daytime
  - Cool (blue/purple) = danger, night, unknown
  - Desaturated = clinical, industrial, oppressive
- **Light placement matters as much as object placement.** Place point lights to highlight focal points, not evenly across the scene
- **Avoid flat ambient-only scenes** — always have contrast between lit and shadowed areas

### Materials & Colour
- **Never leave default grey materials on visible objects**
- **Maximum 3–4 dominant hues per scene.** More than that feels chaotic
- **Use a base, mid, and accent colour:**
  - Base: covers 60–70% of surfaces (ground, walls)
  - Mid: covers 20–30% (secondary structures, props)
  - Accent: covers 5–10% (focal points, highlights, interactive objects)
- **Vary roughness and metallic within the same colour family** to add depth without adding new colours
- **Ground should always be the darkest or most neutral surface** — it anchors the scene

### Environment & Atmosphere
- **Set environment lighting before placing objects** — ambient mode and skybox define the baseline mood everything else is built on
- **Fog adds depth and hides distant clutter.** Use Exponential fog at low density for natural outdoor scenes
- **Trilight ambient** (sky/equator/ground) is almost always better than flat ambient for outdoor scenes

---

## Tool Usage Reference

### Asset Discovery
```
unity_find_assets(type="Prefab", folders=["Assets/Prefabs/Tiles"], includeSize=True)
→ use bounds.size for tiling math, bounds.min/max for edge alignment
```

### Batch Placement (preferred over single instantiation)
```
unity_batch_instantiate(instances=[...], parentInstanceId=<group_go_id>)
→ always parent tiles/props under an empty GameObject for clean hierarchy
```

### Hierarchy Organisation
- Group related objects under named empty GameObjects: "Tiles", "Props", "Lights", "Enemies"
- Use `unity_reparent` to reorganise after the fact
- Never leave objects flat at scene root unless they are top-level groups

### Environment Setup (do this first, before placing objects)
```
unity_set_environment(ambientMode="Trilight", ambientSkyColor=..., fogEnabled=True, ...)
```

### Reading Spatial Context
```
unity_get_transform_and_bounds(instanceId)
→ use bounds.max.y to stack objects precisely
→ use bounds.center for alignment operations
```

### Path Connectivity Check
```
unity_validate_path(groupInstanceId=<path_group_id>, exitNamePattern="end-round")
→ returns { passed, failures: [...], warnings: [] } — use this, not a screenshot, to confirm
  a path is actually connected. See "Path Validation" above for pattern caveats.
```

---

## Tower Defense Specific Guidelines

This is only valid for tower defence games.

- **Path first, towers second.** Always lay the enemy path before placing anything else — everything else is designed around it
- **Validate before proceeding.** After placing (or correcting) path tiles, call `unity_validate_path` on the path group and get `passed: true` before placing towers, props, or anything else. Do not rely on a screenshot to judge connectivity.
- **Tower placement zones** should have clear sightlines to multiple path segments — use bounds to verify coverage
- **Enemy spawn and exit points** must be visually distinct from the rest of the level (different material, landmark prop)
- **Chokepoints** (narrow path segments) are the most interesting tower placement spots — design at least 2 per level
- **Elevation advantage** — towers on raised platforms feel more powerful and look more interesting than flat placement
- **Leave breathing room** — players need to read the path clearly at a glance. Don't clutter the path edges with tall props
