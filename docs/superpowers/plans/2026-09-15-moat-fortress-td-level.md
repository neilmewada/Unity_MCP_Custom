# Moat Fortress TD Level Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the 9x9 serpentine level in `Assets/Scenes/Game.unity` with the 12x12 "Moat Fortress" two-spawn, one-bridge tower-defence layout from the spec, validated by `unity_validate_path`.

**Architecture:** The level is built entirely through the Unity MCP tools (no scripts). Work is grouped by scene hierarchy group — River, Path, Ground, Base, Props, Towers, Lighting — each placed with one `unity_batch_instantiate` call under an empty parent GameObject. "Tests" are `unity_validate_path` calls (connectivity, rotation, scale) and two screenshots at the end.

**Tech Stack:** Unity Editor + `unity-mcp` MCP server tools; FBX tile kit in `Assets/Demo/Models`; git for the one asset rename and the final scene commit.

**Spec:** `docs/superpowers/specs/2026-09-15-moat-fortress-td-level-design.md`

## Global Constraints

- Grid: 12x12, `x` 0..11 west→east, `z` 0..11 south→north, tile centre at integer `(x, 0, z)`.
- Every grid tile (path, river, `tile.fbx`, `tile-tree*`, `tile-hill`, `tile-rock`, `tile-crystal`) is placed at rotation Y ∈ {0, 90, 180, 270} and scale (1,1,1). Never otherwise.
- Only `detail-*` props may use ±5–15° rotation and scale from {0.8, 1.0, 1.3}.
- Unity +Y rotation is clockwise from above: N→E→S→W per +90°.
- All asset paths are `Assets/Demo/Models/<name>.fbx`. Grass variants only (no `snow-` prefix).
- Validator exit pattern is `tile-end-round`, spawn pattern is `spawn`.
- Never guess tile orientation for a suffix-less tile; verify visually first (Task 1).
- Use `unity_batch_instantiate` for any placement of 2+ objects.

---

### Task 1: Orientation check of unverified tiles

**Files:** none (scene-only, temporary objects)

**Interfaces:**
- Produces: a recorded decision `BRIDGE_AXIS` ∈ {`N_S`, `E_W`} and confirmation (or correction) of the open edges for `tile-split-3way-E_N_W`, `tile-river-corner-S_E`, `tile-end-round-N`, `tile-spawn-end-round-N`. Later tasks use `BRIDGE_AXIS` to pick the bridge rotation.

- [ ] **Step 1: Instantiate the five test tiles in a row far from the grid, all at rotation 0**

```
unity_batch_instantiate(instances=[
  {assetPath:"Assets/Demo/Models/tile-river-bridge.fbx",        position:{x:0, y:0, z:20}, rotation:{x:0,y:0,z:0}},
  {assetPath:"Assets/Demo/Models/tile-split-3way-E_N_W.fbx",    position:{x:2, y:0, z:20}, rotation:{x:0,y:0,z:0}},
  {assetPath:"Assets/Demo/Models/tile-river-corner-S_E.fbx",    position:{x:4, y:0, z:20}, rotation:{x:0,y:0,z:0}},
  {assetPath:"Assets/Demo/Models/tile-end-round-N.fbx",         position:{x:6, y:0, z:20}, rotation:{x:0,y:0,z:0}},
  {assetPath:"Assets/Demo/Models/tile-spawn-end-round-N.fbx",   position:{x:8, y:0, z:20}, rotation:{x:0,y:0,z:0}}
])
```
Record the five returned instanceIds.

- [ ] **Step 2: Point the Main Camera straight down at the row and screenshot the game view**

```
unity_set_transform(instanceId=292388, position:{x:4, y:8, z:20}, rotation:{x:90, y:0, z:0})
unity_screenshot(view="game")
```
Then Read the returned PNG. With the camera at rotation (90,0,0), the top of the image is world +Z (N) and the right of the image is world +X (E).

- [ ] **Step 3: Record findings**

For each tile write down which edges show a dirt/path opening (or water for the river corner). Expected: split opens E, N, W; river corner opens S, E; end-round opens N; spawn-end-round opens N. For the bridge, note whether the walkable deck runs top↔bottom (`N_S`) or left↔right (`E_W`). If any expected suffix is wrong, write the corrected edges in this plan's Task 4 notes before continuing.

- [ ] **Step 4: Delete the five test tiles**

Call `unity_destroy(instanceId=<id>, requireConfirm=false)` for each of the five ids from Step 1.

- [ ] **Step 5: Restore the camera to its original transform**

```
unity_set_transform(instanceId=292388, position:{x:4.52, y:4.4, z:-5.36}, rotation:{x:24.89, y:0, z:0})
```

---

### Task 2: Rename the bridge asset with its open-edge suffix

**Files:**
- Rename: `Assets/Demo/Models/tile-river-bridge.fbx` → `Assets/Demo/Models/tile-river-bridge-<BRIDGE_AXIS>.fbx`
- Rename: `Assets/Demo/Models/tile-river-bridge.fbx.meta` → matching `.meta`

**Interfaces:**
- Consumes: `BRIDGE_AXIS` from Task 1.
- Produces: `BRIDGE_PATH` = `Assets/Demo/Models/tile-river-bridge-<BRIDGE_AXIS>.fbx`, used in Task 4.

- [ ] **Step 1: Confirm the meta file exists**

Run: `ls Assets/Demo/Models/tile-river-bridge.fbx*`
Expected: both `tile-river-bridge.fbx` and `tile-river-bridge.fbx.meta` listed.

- [ ] **Step 2: Rename both files together with git so the GUID is preserved**

Substitute the axis found in Task 1 (example shown for `N_S`):
```bash
git mv Assets/Demo/Models/tile-river-bridge.fbx      Assets/Demo/Models/tile-river-bridge-N_S.fbx
git mv Assets/Demo/Models/tile-river-bridge.fbx.meta Assets/Demo/Models/tile-river-bridge-N_S.fbx.meta
```

- [ ] **Step 3: Verify Unity sees the renamed asset**

```
unity_find_assets(folders=["Assets/Demo/Models"], nameContains="river-bridge", pathsOnly=True)
```
Expected: the list contains the new name and not the old one. If it still shows the old name, the Editor has not refreshed; click into the Unity window (or ask the user to) and re-run.

- [ ] **Step 4: Commit the rename**

```bash
git commit -m "Suffix tile-river-bridge with its open path edges so the validator recognises it

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01GGjJB9gRUndPZCESjdYcL6"
```

---

### Task 3: Clear the old level and create the new group parents

**Files:** none (scene only)

**Interfaces:**
- Produces: instanceIds `PATH_GROUP`, `RIVER_GROUP`, `GROUND_GROUP`, `BASE_GROUP`, `PROPS_GROUP`, `TOWERS_GROUP` for every later batch call.

- [ ] **Step 1: Destroy the old groups and the old highlight light**

Call `unity_destroy(instanceId=<id>, requireConfirm=false)` for each:
- `-- Path Tiles 9x9 --` = -613694
- `-- Ground --` = -637310
- `-- Towers --` = -637318
- `-- Props --` = -637326
- `Tower Highlight` = -638236

- [ ] **Step 2: Confirm only the intended objects remain**

```
unity_hierarchy_tree(maxDepth=1)
```
Expected roots: Main Camera, Directional Light, Ground Backdrop, Fill Light. Nothing else.

- [ ] **Step 3: Create the six empty group parents at the origin**

Call `unity_create_gameobject(name=<name>, position={x:0,y:0,z:0})` for `-- Path --`, `-- River --`, `-- Ground --`, `-- Base --`, `-- Props --`, `-- Towers --`. Record each instanceId.

---

### Task 4: River and Path groups, then validate connectivity

**Files:** none (scene only)

**Interfaces:**
- Consumes: `RIVER_GROUP`, `PATH_GROUP` (Task 3); `BRIDGE_PATH` and `BRIDGE_AXIS` (Tasks 1–2).
- Produces: a validated path; `PATH_GROUP` is what Task 9's final validation re-runs.

- [ ] **Step 1: Place the 15 river tiles**

`RS` = `Assets/Demo/Models/tile-river-straight.fbx`, `RC` = `Assets/Demo/Models/tile-river-corner-N_W.fbx` (verified: opens N,W at rot 0; was mislabeled S_E).
```
unity_batch_instantiate(parentInstanceId=RIVER_GROUP, instances=[
  {assetPath:RS, position:{x:0,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RS, position:{x:1,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RS, position:{x:2,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RS, position:{x:3,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RS, position:{x:4,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RS, position:{x:6,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RS, position:{x:7,y:0,z:4}, rotation:{x:0,y:90,z:0}},
  {assetPath:RC, position:{x:8,y:0,z:4}, rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:5},  rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:6},  rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:7},  rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:8},  rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:9},  rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:10}, rotation:{x:0,y:0,z:0}},
  {assetPath:RS, position:{x:8,y:0,z:11}, rotation:{x:0,y:0,z:0}}
])
```
Expected: `succeeded: 15, failed: 0`. If Task 1 showed the river corner opens edges other than S,E at rot 0, change its rotation so the world-space openings are N and W.

- [ ] **Step 2: Place the 34 path tiles**

`ST` = `tile-straight-N_S.fbx`, `CO` = `tile-corner-square-N_W.fbx`, `SP` = `tile-split-3way-E_N_W.fbx`, `SA` = `tile-spawn-end-N.fbx`, `SB` = `tile-spawn-end-round-N.fbx`, `EN` = `tile-end-round-N.fbx`, all under `Assets/Demo/Models/`. Bridge rotation: `y:0` if `BRIDGE_AXIS` is `N_S`, `y:90` if `E_W`.
```
unity_batch_instantiate(parentInstanceId=PATH_GROUP, instances=[
  {assetPath:SA, position:{x:0,y:0,z:9},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:1,y:0,z:9},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:2,y:0,z:9},  rotation:{x:0,y:90,z:0}},
  {assetPath:CO, position:{x:3,y:0,z:9},  rotation:{x:0,y:270,z:0}},
  {assetPath:ST, position:{x:3,y:0,z:8},  rotation:{x:0,y:0,z:0}},
  {assetPath:CO, position:{x:3,y:0,z:7},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:4,y:0,z:7},  rotation:{x:0,y:90,z:0}},
  {assetPath:SP, position:{x:5,y:0,z:7},  rotation:{x:0,y:270,z:0}},
  {assetPath:SB, position:{x:6,y:0,z:11}, rotation:{x:0,y:180,z:0}},
  {assetPath:ST, position:{x:6,y:0,z:10}, rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:6,y:0,z:9},  rotation:{x:0,y:0,z:0}},
  {assetPath:CO, position:{x:6,y:0,z:8},  rotation:{x:0,y:0,z:0}},
  {assetPath:CO, position:{x:5,y:0,z:8},  rotation:{x:0,y:180,z:0}},
  {assetPath:ST, position:{x:5,y:0,z:6},  rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:5,y:0,z:5},  rotation:{x:0,y:0,z:0}},
  {assetPath:BRIDGE_PATH, position:{x:5,y:0,z:4}, rotation:{x:0,y:90,z:0}},  // BRIDGE_AXIS verified E_W
  {assetPath:ST, position:{x:5,y:0,z:3},  rotation:{x:0,y:0,z:0}},
  {assetPath:CO, position:{x:5,y:0,z:2},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:6,y:0,z:2},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:7,y:0,z:2},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:8,y:0,z:2},  rotation:{x:0,y:90,z:0}},
  {assetPath:ST, position:{x:9,y:0,z:2},  rotation:{x:0,y:90,z:0}},
  {assetPath:CO, position:{x:10,y:0,z:2}, rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:10,y:0,z:3}, rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:10,y:0,z:4}, rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:10,y:0,z:5}, rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:10,y:0,z:6}, rotation:{x:0,y:0,z:0}},
  {assetPath:ST, position:{x:10,y:0,z:7}, rotation:{x:0,y:0,z:0}},
  {assetPath:EN, position:{x:10,y:0,z:8}, rotation:{x:0,y:180,z:0}}
])
```
Expected: `succeeded: 29, failed: 0` (29 path cells including the bridge).

- [ ] **Step 3: Run the connectivity validator**

```
unity_validate_path(groupInstanceId=PATH_GROUP, spawnNamePattern="spawn", exitNamePattern="tile-end-round")
```
Expected: `passed: true, failures: [], warnings: []`.

- [ ] **Step 4: If it fails, fix only the flagged tile**

Read each failure's `position`, `direction`, `reason`. Re-derive that tile's needed world openings from the spec map, compute the rotation with the N→E→S→W clockwise cycle, apply with `unity_set_transform(instanceId, rotation)`, and re-run Step 3. Do not rotate neighbours to compensate.

- [ ] **Step 5: Run the validator on the River group for hygiene only**

```
unity_validate_path(groupInstanceId=RIVER_GROUP)
```
Expected: `passed: true`. Only rotation/scale failures are possible here; fix with `unity_set_transform`.

---

### Task 5: Ground fill and full-tile decoration

**Files:** none (scene only)

**Interfaces:**
- Consumes: `GROUND_GROUP`.
- Produces: every non-path, non-river cell covered.

- [ ] **Step 1: Compute the plain fill cell list**

All 144 cells minus the 29 path cells (Task 4 Step 2) minus the 15 river cells (Task 4 Step 1) minus the 23 decoration cells in Step 2 below. Write the list out explicitly before calling; it should have 77 entries.

Path cells: (0,9)(1,9)(2,9)(3,9)(3,8)(3,7)(4,7)(5,7)(6,11)(6,10)(6,9)(6,8)(5,8)(5,6)(5,5)(5,4)(5,3)(5,2)(6,2)(7,2)(8,2)(9,2)(10,2)(10,3)(10,4)(10,5)(10,6)(10,7)(10,8) — 29 cells. (The bridge (5,4) is a path cell, not a river cell.)
River cells: (0..4,4)(6,4)(7,4)(8,4)(8,5..11) — 15 cells.
Decoration cells: listed in Step 2 — 23 cells.
Plain fill: 144 − 29 − 15 − 23 = 77 cells.

- [ ] **Step 2: Place decoration tiles (rotation varies among 0/90/180/270, scale 1)**

Paths: `TQ` tile-tree-quad, `TD` tile-tree-double, `TR` tile-tree, `HL` tile-hill, `RK` tile-rock, `CR` tile-crystal (all `Assets/Demo/Models/<name>.fbx`).
```
unity_batch_instantiate(parentInstanceId=GROUND_GROUP, instances=[
  // South-west forest
  {assetPath:TQ, position:{x:0,y:0,z:0}, rotation:{x:0,y:0,z:0}},
  {assetPath:TR, position:{x:1,y:0,z:0}, rotation:{x:0,y:90,z:0}},
  {assetPath:TQ, position:{x:2,y:0,z:0}, rotation:{x:0,y:180,z:0}},
  {assetPath:HL, position:{x:3,y:0,z:0}, rotation:{x:0,y:270,z:0}},
  {assetPath:TR, position:{x:0,y:0,z:1}, rotation:{x:0,y:180,z:0}},
  {assetPath:TQ, position:{x:1,y:0,z:1}, rotation:{x:0,y:90,z:0}},
  {assetPath:RK, position:{x:2,y:0,z:1}, rotation:{x:0,y:0,z:0}},
  {assetPath:TQ, position:{x:0,y:0,z:2}, rotation:{x:0,y:270,z:0}},
  {assetPath:TR, position:{x:1,y:0,z:2}, rotation:{x:0,y:0,z:0}},
  // Spawn A frame
  {assetPath:RK, position:{x:0,y:0,z:8},  rotation:{x:0,y:90,z:0}},
  {assetPath:TR, position:{x:0,y:0,z:10}, rotation:{x:0,y:270,z:0}},
  {assetPath:TQ, position:{x:0,y:0,z:11}, rotation:{x:0,y:90,z:0}},
  {assetPath:TD, position:{x:1,y:0,z:11}, rotation:{x:0,y:0,z:0}},
  {assetPath:TR, position:{x:2,y:0,z:11}, rotation:{x:0,y:180,z:0}},
  // Spawn B frame
  {assetPath:RK, position:{x:5,y:0,z:11}, rotation:{x:0,y:180,z:0}},
  {assetPath:TD, position:{x:7,y:0,z:11}, rotation:{x:0,y:90,z:0}},
  // Base compound
  {assetPath:CR, position:{x:9,y:0,z:9},   rotation:{x:0,y:0,z:0}},
  {assetPath:CR, position:{x:11,y:0,z:10}, rotation:{x:0,y:180,z:0}},
  {assetPath:HL, position:{x:10,y:0,z:10}, rotation:{x:0,y:90,z:0}},
  {assetPath:TD, position:{x:9,y:0,z:10},  rotation:{x:0,y:270,z:0}},
  {assetPath:TR, position:{x:9,y:0,z:11},  rotation:{x:0,y:90,z:0}},
  {assetPath:TD, position:{x:10,y:0,z:11}, rotation:{x:0,y:180,z:0}},
  {assetPath:TQ, position:{x:11,y:0,z:11}, rotation:{x:0,y:0,z:0}}
])
```
Expected: `succeeded: 23`.

- [ ] **Step 3: Place the 77 plain `tile.fbx` cells**

One `unity_batch_instantiate(parentInstanceId=GROUND_GROUP, instances=[...])` with `assetPath:"Assets/Demo/Models/tile.fbx"`, `rotation:{x:0,y:0,z:0}` and each cell from the Step 1 list. Expected: `succeeded: 77`.

- [ ] **Step 4: Hygiene validate the Ground group**

```
unity_validate_path(groupInstanceId=GROUND_GROUP)
```
Expected: `passed: true` (no rotation/scale failures).

- [ ] **Step 5: Sanity-count the hierarchy**

`unity_hierarchy_tree(rootInstanceId=GROUND_GROUP, maxDepth=1)` → 100 children (23 + 77). Combined with 29 path + 15 river = 144 cells, every cell covered exactly once.

---

### Task 6: Base compound and detail props

**Files:** none (scene only)

**Interfaces:**
- Consumes: `BASE_GROUP`, `PROPS_GROUP`.
- Produces: `BASE_LIGHT` instanceId (used by Task 8 for lighting tweaks).

- [ ] **Step 1: Place the keep and hut**

```
unity_batch_instantiate(parentInstanceId=BASE_GROUP, instances=[
  {assetPath:"Assets/Demo/Models/wood-structure-high.fbx", position:{x:10,y:0.2,z:9}, rotation:{x:0,y:180,z:0}},
  {assetPath:"Assets/Demo/Models/wood-structure.fbx",      position:{x:11,y:0.2,z:9}, rotation:{x:0,y:270,z:0}}
])
```
`y:0.2` puts them on top of the ground tile surface (tile.fbx max.y = 0.2).

- [ ] **Step 2: Create the base point light**

```
unity_create_gameobject(name="Base Light", parentInstanceId=BASE_GROUP, position:{x:10,y:1.5,z:8.5})
unity_add_component(instanceId=<Base Light id>, typeName="Light",
  properties={"type":"Point","color":{"r":1,"g":0.62,"b":0.3,"a":1},"intensity":2.0,"range":4.0})
```
Record `BASE_LIGHT`.

- [ ] **Step 3: Place detail props in clusters of three, on plain cells only**

Every prop `y:0.2` (on the tile surface). Paths under `Assets/Demo/Models/`.
```
unity_batch_instantiate(parentInstanceId=PROPS_GROUP, instances=[
  // rocks cluster, forest edge
  {assetPath:"detail-rocks.fbx",       position:{x:2.2,y:0.2,z:3.1}, rotation:{x:0,y:12,z:0},  scale:{x:1,y:1,z:1}},
  {assetPath:"detail-rocks.fbx",       position:{x:3.3,y:0.2,z:2.8}, rotation:{x:0,y:-8,z:0},  scale:{x:1.3,y:1.3,z:1.3}},
  {assetPath:"detail-rocks-large.fbx", position:{x:3.9,y:0.2,z:1.2}, rotation:{x:0,y:5,z:0},   scale:{x:0.8,y:0.8,z:0.8}},
  // trees cluster, north-west
  {assetPath:"detail-tree.fbx",        position:{x:1.2,y:0.2,z:10.3}, rotation:{x:0,y:15,z:0}, scale:{x:1,y:1,z:1}},
  {assetPath:"detail-tree-large.fbx",  position:{x:1.8,y:0.2,z:9.7},  rotation:{x:0,y:-10,z:0},scale:{x:1.3,y:1.3,z:1.3}},
  {assetPath:"detail-tree.fbx",        position:{x:1.3,y:0.2,z:3.3},  rotation:{x:0,y:7,z:0},  scale:{x:0.8,y:0.8,z:0.8}},
  // crystals along east edge
  {assetPath:"detail-crystal.fbx",       position:{x:11.2,y:0.2,z:3.2}, rotation:{x:0,y:9,z:0},  scale:{x:1,y:1,z:1}},
  {assetPath:"detail-crystal-large.fbx", position:{x:11.1,y:0.2,z:5.1}, rotation:{x:0,y:-14,z:0},scale:{x:0.8,y:0.8,z:0.8}},
  {assetPath:"detail-crystal.fbx",       position:{x:11.3,y:0.2,z:6.8}, rotation:{x:0,y:6,z:0},  scale:{x:1.3,y:1.3,z:1.3}},
  // singles
  {assetPath:"detail-rocks-large.fbx", position:{x:7.1,y:0.2,z:10.2}, rotation:{x:0,y:-11,z:0},scale:{x:1,y:1,z:1}},
  {assetPath:"detail-dirt.fbx",        position:{x:8.2,y:0.2,z:0.1},  rotation:{x:0,y:13,z:0}, scale:{x:1.3,y:1.3,z:1.3}},
  {assetPath:"detail-dirt.fbx",        position:{x:10.9,y:0.2,z:0.2}, rotation:{x:0,y:-6,z:0}, scale:{x:0.8,y:0.8,z:0.8}}
])
```
Expected: `succeeded: 12`. Check no prop cell is a path, river, premium, or decoration cell (the positions above are on plain cells (2,3)(3,3)(4,1)(1,10)(2,10)(1,3)(11,3)(11,5)(11,7)(7,10)(8,0)(11,0)).

---

### Task 7: Example towers

**Files:** none (scene only)

**Interfaces:**
- Consumes: `TOWERS_GROUP`.

- [ ] **Step 1: Place the three tower bodies on the tile surface**

```
unity_batch_instantiate(parentInstanceId=TOWERS_GROUP, instances=[
  {assetPath:"Assets/Demo/Models/tower-round-build-d.fbx",  position:{x:4,y:0.2,z:8}, rotation:{x:0,y:0,z:0}},
  {assetPath:"Assets/Demo/Models/tower-square-build-d.fbx", position:{x:9,y:0.2,z:3}, rotation:{x:0,y:0,z:0}},
  {assetPath:"Assets/Demo/Models/tower-round-build-b.fbx",  position:{x:9,y:0.2,z:6}, rotation:{x:0,y:0,z:0}}
])
```
Record each instance's returned `bounds.max.y` as `TOP_1`, `TOP_2`, `TOP_3`.

- [ ] **Step 2: Place one weapon on each tower top, facing the nearest path**

```
unity_batch_instantiate(parentInstanceId=TOWERS_GROUP, instances=[
  {assetPath:"Assets/Demo/Models/weapon-ballista.fbx", position:{x:4,y:TOP_1,z:8}, rotation:{x:0,y:180,z:0}},
  {assetPath:"Assets/Demo/Models/weapon-cannon.fbx",   position:{x:9,y:TOP_2,z:3}, rotation:{x:0,y:270,z:0}},
  {assetPath:"Assets/Demo/Models/weapon-turret.fbx",   position:{x:9,y:TOP_3,z:6}, rotation:{x:0,y:90,z:0}}
])
```

- [ ] **Step 3: Verify stacking**

`unity_get_transform_and_bounds` on each weapon: `bounds.min.y` must equal the tower's `bounds.max.y` within 0.01. Fix with `unity_set_transform` if not.

---

### Task 8: Lighting, environment, backdrop, camera

**Files:** none (scene only)

**Interfaces:**
- Consumes: Directional Light = 292396, Fill Light = -638228, Ground Backdrop = -638208, Main Camera = 292388.

- [ ] **Step 1: Key light**

```
unity_set_transform(instanceId=292396, rotation:{x:50,y:-35,z:0})
unity_set_component_property(instanceId=292396, typeName="Light",
  properties={"color":{"r":1,"g":0.89,"b":0.72,"a":1},"intensity":1.2})
```

- [ ] **Step 2: Fill light**

```
unity_set_transform(instanceId=-638228, rotation:{x:35,y:140,z:0})
unity_set_component_property(instanceId=-638228, typeName="Light",
  properties={"color":{"r":0.62,"g":0.72,"b":1,"a":1},"intensity":0.35})
```

- [ ] **Step 3: Environment**

```
unity_set_environment(ambientMode="Trilight",
  ambientSkyColor={r:0.75,g:0.84,b:0.94,a:1},
  ambientEquatorColor={r:0.79,g:0.72,b:0.63,a:1},
  ambientGroundColor={r:0.14,g:0.2,b:0.12,a:1},
  fogEnabled=True, fogMode="Exponential", fogColor={r:0.56,g:0.64,b:0.55,a:1}, fogDensity=0.012)
```

- [ ] **Step 4: Backdrop**

```
unity_set_transform(instanceId=-638208, position:{x:5.5,y:-0.05,z:5.5}, scale:{x:6,y:1,z:6})
```
(A Unity Plane is 10 units per unit scale, so scale 6 = 60x60.) Then `unity_get_components(instanceId=-638208)` to find the Renderer material; if it is a default grey material, leave it — the fog and ambient ground colour will tint it — but note it in the final report.

- [ ] **Step 5: Camera**

```
unity_set_transform(instanceId=292388, position:{x:5.5,y:11,z:-3.5}, rotation:{x:55,y:0,z:0})
```

---

### Task 9: Final verification and commit

**Files:**
- Modify: `Assets/Scenes/Game.unity` (saved by the Editor)

- [ ] **Step 1: Re-run the path validator one last time**

```
unity_validate_path(groupInstanceId=PATH_GROUP, spawnNamePattern="spawn", exitNamePattern="tile-end-round")
```
Expected: `passed: true`.

- [ ] **Step 2: Screenshots**

`unity_screenshot(view="game")` then `unity_screenshot(view="scene")`; Read both PNGs. Check: base reads as the focal point, both spawns distinct, bridge is the only crossing, no seams between tiles, no prop sitting on a path or river tile, camera frames all 12x12. Adjust camera position/pitch and re-shoot once if the board is cut off.

- [ ] **Step 3: Save the scene**

The MCP tools mark the scene dirty; ask the user to press Cmd+S in Unity if `git status` does not show `Assets/Scenes/Game.unity` modified after the build. Verify with `git status --short Assets/Scenes/Game.unity`.

- [ ] **Step 4: Commit**

```bash
git add Assets/Scenes/Game.unity docs/superpowers/plans/2026-09-15-moat-fortress-td-level.md
git commit -m "Build Moat Fortress two-spawn tower defence level in Game.unity

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01GGjJB9gRUndPZCESjdYcL6"
```
