# Unity MCP — Level Design Guide

## Project Overview
This is a Unity project with an MCP server bridge. Agents (Claude, etc.) has direct access to the Unity Editor via MCP tools to assist with level design, scene setup, and GameObject management.

## Memory
Facts about specific asset kits (orientations, pivots, heights, naming conventions and quirks)
live in `docs/memory/kits/<asset folder with "/" → "__">.md`, and tool/bridge quirks live in
`docs/memory/tools.md`. Read the relevant files before planning; the level skills also read and
update them. This file holds only rules that apply to every kit.

Genre-specific design guidance lives in `docs/design/genres/` — read the matching file only when
building a level of that genre.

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

**Screenshots are not how you verify connectivity.** A screenshot cannot reliably show whether
two pieces' edges truly match. Use `unity_validate_path` instead — see "Level Validation" below.

---

## Grid Pieces & Orientation

- **Unity's +Y rotation is clockwise when viewed from above** (`Quaternion.Euler(0,90,0) *
  Vector3.forward == Vector3.right`, i.e. N→E→S→W→N per 90° step, with local `+Z = N`,
  `+X = E`). Compute rotations with this cycle, not the reverse.
- **Grid pieces must never be rotated off a 90° step, and must never be scaled away from
  (1,1,1).** This applies to every piece with its own square footprint — connecting pieces,
  ground fill, and full-tile decoration — because a non-90° rotation or a non-unit scale breaks
  the seam with neighbors. The rotation and scale variation under "Scale & Variation" below
  applies only to small standalone decorative props.
- **An asset's name is a claim about its orientation, not a fact derived from its mesh.** Kits
  that encode open edges or slope directions in their names can be mislabelled, and a
  consistently mislabelled piece is self-consistent and can pass validation. Trust only the
  facts marked *verified* in the kit's memory file; verify anything marked *assumed* (or not
  yet recorded) before relying on it.

### Level Validation

After placing connecting pieces (and after any correction), call `unity_validate_path` on their
group and confirm `passed: true` before moving on to anything else:

```
unity_validate_path(groupInstanceId=<group_id>, spawnNamePattern=..., exitNamePattern=...)
```

- Check the actual asset names in use (and the kit's memory file) before choosing the start/end
  name patterns — a pattern that is a substring of another piece's name will misclassify it.
- The validator also flags non-90° rotation and non-1:1:1 scale on *any* piece with geometry in
  the checked group, so running it on fill or prop groups catches stray rotation/scale mistakes
  there too.
- Elevation pieces are checked against their mesh: declared slopes must really descend, and
  surfaces must meet their neighbors without a height gap. Edges that touch nothing in the
  checked set are only warnings — validate raised areas together with their surrounding ground
  to cover every seam.

---

## Level Design Principles

### Layout & Composition
- **Never use a perfect uniform grid.** Offset every 2nd row by half a tile, add subtle rotation variation (±5–15°) to organic props (small standalone decorative props only — never grid pieces, see "Grid Pieces & Orientation")
- **Every level needs a focal point** — one dominant structure, light source, or landmark the player's eye is drawn to immediately
- **Zone your layout** — safe areas, traversal areas, challenge areas. Each zone should feel distinct
- **Create natural flow** — place objects so they guide the player forward without explicit signage
- **Rule of thirds** — avoid centering everything. Offset key objects to 1/3 or 2/3 of the play space
- **Mix open and tight spaces** — alternating wide and narrow areas creates pacing rhythm

### Scale & Variation
- **These rules are for small standalone decorative props only — never for grid pieces**
  (see "Grid Pieces & Orientation" above). A grid piece at a non-90° rotation or a non-1.0
  scale is a bug, not variety.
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
unity_find_assets(folders=["Assets/<kit folder>"], includeSize=True)
→ use bounds.size for tiling math, bounds.min/max for edge alignment
```

### Batch Placement (preferred over single instantiation)
```
unity_batch_instantiate(instances=[...], parentInstanceId=<group_go_id>)
→ always parent pieces/props under an empty GameObject for clean hierarchy
```

### Hierarchy Organisation
- Group related objects under named empty GameObjects: "Tiles", "Props", "Lights", etc.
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

### Connectivity Check
```
unity_validate_path(groupInstanceId=<group_id>, ...)
→ returns { passed, failures: [...], warnings: [] } — use this, not a screenshot, to confirm
  pieces are actually connected. See "Level Validation" above for pattern caveats.
```
