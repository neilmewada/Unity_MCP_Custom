---
scope: unity-mcp bridge (Assets/MCP/Editor) and Claude Code harness
updated: 2026-10-25
---

# Tool quirks

One bullet per fact. Always read before planning; add to it when a tool surprises you.

## Bridge
- `unity_add_component` needs the fully qualified type name (`UnityEngine.Light`); the short name returns "type not found". `unity_set_component_property` accepts the short name — verified 2026-09-15
- There is no scene-save command; MCP edits live in memory until the user presses Cmd+S. `osascript` keystrokes are blocked — ask the user to save — verified 2026-09-15
- Renaming assets on disk (`git mv`) is invisible to `unity_find_assets` until an asset refresh. Only `unity_create_material_asset` triggers `AssetDatabase.Refresh()` — create/overwrite any material to force it — verified 2026-09-15
- Editing any script under `Assets/MCP/Editor` stops the bridge; the user must click Start Server, then `/mcp` reconnect. Check `~/Library/Logs/Unity/Editor.log` for "error CS" before asking — verified 2026-10-02
- `unity_hierarchy_tree(maxDepth=1)` still returns the full nested tree — verified 2026-09-15
- `unity_list_gameobjects(pathPrefix=...)` does not filter; use `unity_hierarchy_tree(rootInstanceId=<group>)` for per-group child counts — verified 2026-10-02
- `unity_find_assets(type="Prefab")` filters on `.prefab`; omit `type` for `.fbx` kits. `nameContains` matches the filename without extension — verified 2026-09-14
- `unity_screenshot(view="game")` renders a flat grey background when the scene has no skybox; for a portfolio shot set `Camera.clearFlags="SolidColor"` and `backgroundColor` (the fog colour works) via `unity_set_component_property` — verified 2026-10-25
- `unity_validate_path` parses names from the asset file, so renaming snow tiles to carry suffixes/ramp tokens (`git mv` of `.fbx` + `.meta`, then a material create to refresh) is required before a snow path can be validated — verified 2026-10-25

## Validator (`unity_validate_path`)
- Exit pattern for the Demo kit must be `tile-end-round`, not `end-round` — `tile-spawn-end-round-N` contains `end-round` and would be classed as an exit — verified 2026-09-15
- Rotation/scale sweep checks every descendant mesh, so prefabs with internally rotated/scaled sub-parts (e.g. `tower-round-crystals`: 45°, scale 0.5) report failures that are not placement errors. Check the placed root's transform first — verified 2026-10-02
- `passed: true` means the path tiles are self-consistent, not that labels are true: a kit whose every instance of a tile is mislabelled by the same rotation passes. Elevation `ramp<dirs>` tiles are the exception — they are checked against the mesh — verified 2026-09-15 / 2026-10-02
- Elevation checks: a ramp edge not lower than the tile centre fails (mislabelled asset); a height seam mismatch with a touching tile fails (wrong rotation). Edges touching nothing in the checked set are warnings — validate plateau + surrounding ground together via `instanceIds` — verified 2026-10-02
- Stacked tiles break the neighbour search: when a plateau's base `tile.fbx` (y=0) sits under a path tile (y=0.2), any path edge facing that cell reports "ambiguous neighbors". Leave the base tiles out of `instanceIds` (keep ring, top-fill and path tiles) — the seam checks still cover every edge — verified 2026-10-25
- The validator's rotation/scale sweep flags every `detail-*` prop in a Props group (free rotation/scale is intended for them); a Props-group run never passes and that is not a defect — verified 2026-10-25
