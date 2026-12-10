# Agentic Workflow for Game Level Design in Unity

An AI agent that designs modular game levels **with** the developer, builds them in the Unity Editor through MCP tools, **checks its own work against the live scene**, fixes what it got wrong, and remembers what it learned for next time.

---

## Why

Modular levels are built from hundreds of tiles that each have to be placed, rotated and connected. LLM agents can place tiles in seconds, but they can't tell whether the level they built is actually correct: a screenshot can look fine while path tiles fail to connect, and the agent's own report describes what it *meant* to do. The developer ends up checking the agent's work.

This project closes that gap with three ideas:

- **Verify against the real scene.** A deterministic level validator reads positions, rotations, bounds and mesh geometry straight from Unity: no screenshots, no LLM judge.
- **Keep the designer in control.** The agent asks design questions, proposes layouts, and builds only a specification the developer has approved twice.
- **Remember verified facts.** What one build learns about an asset kit is written to project memory and used by the next build.

---

## How it works

```
 Developer ──▶ Claude Code (agent harness + MCP client)
                 │  AGENTS.md / CLAUDE.md, planning + execution skills,
                 │  reviewer subagent, project memory (docs/memory)
                 │
                 │  MCP over streamable HTTP  ·  http://127.0.0.1:8000/mcp
                 ▼
               Python FastMCP tool server  (21 typed unity_* tools, Pydantic validation)
                 │
                 │  HTTP/JSON  ·  http://127.0.0.1:8080 (loopback only)
                 ▼
               Unity Editor bridge (C#)  ──▶  main-thread queue  ──▶  scene (with Undo)
                                              level validator (unity_validate_path)
```

- **Agent layer:** Claude Code runs the agent. Its behavior is defined entirely by Markdown: project rules, two skills, a reviewer prompt and memory files. The model itself is not modified.
- **MCP tool server** (`Assets/MCP/Editor/Server/server.py`): exposes 21 `unity_*` tools. Each tool has a Pydantic argument model, so malformed calls are rejected before they reach Unity. Every result uses one `ok` / `err` envelope with an error code. Calls time out after 5 s and are never retried silently.
- **Unity Editor bridge** (`Assets/MCP/Editor/Scripts/UnityMcpBridgeServer.cs`): an `HttpListener` that queues each request onto the Editor main thread. Every change goes through Undo, and a batch placement is a single Undo group. The bridge shuts down cleanly before script recompilation and restarts afterwards if the developer had started it.

### The workflow

```
Brief → Inspect → Plan ─▶ Approval 1 (design) → Build spec → Independent review ─▶ Approval 2 (spec)
      → Build → Validate ─┬─ pass → Report → developer saves the scene
                          └─ fail → fix only the flagged tile → re-validate (max 3 attempts)
                                    structural failure or 3 fails → stop and hand back to the developer
Project memory: read before planning, verified facts written back after a successful build
```

| Piece | Where | What it does |
|---|---|---|
| Project rules | [`CLAUDE.md`](CLAUDE.md) (via [`AGENTS.md`](AGENTS.md)) | Rules for every kit: plan first, compute positions from measured bounds, batch placements, validate instead of screenshotting |
| Planning skill | [`.claude/skills/unity-level-planning/`](.claude/skills/unity-level-planning/SKILL.md) | Reads memory and assets, asks design questions, proposes 2–3 layouts, writes the build spec, sends it to a fresh reviewer subagent ([`spec-reviewer-prompt.md`](.claude/skills/unity-level-planning/spec-reviewer-prompt.md)), stops twice for approval |
| Execution skill | [`.claude/skills/unity-level-execution/`](.claude/skills/unity-level-execution/SKILL.md) | Builds the approved spec group by group, validates, corrects flagged tiles, records changes under **Deviations**, writes verified facts to memory |
| Build specs | [`docs/level-plans/`](docs/level-plans/) | One reviewed, approved spec per level, with exact assets, positions and rotations |
| Project memory | [`docs/memory/`](docs/memory/) | One file per asset kit plus [`tools.md`](docs/memory/tools.md). One line per fact, each marked *verified* (with how and when) or *assumed* |
| Genre guidance | [`docs/design/genres/`](docs/design/genres/) | Read only when building a level of that genre |

### The level validator

`unity_validate_path` checks a group of placed pieces in the live scene and returns `{ passed, failures[], warnings[] }`:

- **Alignment:** rotation on a 90° step (±2°) and scale 1:1:1 (±2%).
- **Connections:** each open edge (read from the tile's name suffix, e.g. `tile-corner-square-N_W`) must touch exactly one neighbor that connects back. Neighbors are found from real world-space bounds, not a fixed grid. Failures are reported as dangling, mismatched or ambiguous edges.
- **Elevation:** ramp tiles are checked against their **mesh**. Declared slopes must really descend, and surfaces must meet their neighbors without a height step.
- **Route completeness:** a breadth-first search from every spawn to an exit. Unreachable exits and orphaned end points are reported as structural failures.

Each failure names the piece, its position, the direction and the reason, so the agent knows exactly which tile to rotate or swap. A failure that doesn't name a tile is structural, and the build stops for the developer.

> **Known limit:** connections are checked against tile *names*. A kit that mislabels every copy of a tile the same way is self-consistent and will pass. That's why kit facts in memory are marked *verified* or *assumed*, and why the final visual check stays in the loop.

---

## Getting started

### Requirements

| Component | Version |
|---|---|
| Unity Editor | **6000.3.11f1** (Unity 6.3 LTS), URP. Uses `com.unity.nuget.newtonsoft-json` |
| Python | 3.10+ with `mcp[cli]` below version 2 (`httpx` and `pydantic` come with it) |
| Agent | [Claude Code](https://docs.claude.com/en/docs/claude-code) CLI, signed in |
| OS | Developed and tested on macOS |

### Setup

Start the components in this order. Each one connects to the one below it.

1. **Install the Python dependency**
   ```bash
   pip install "mcp[cli]<2"
   ```
2. **Open the project in Unity** and wait for script compilation to finish.
3. **Start the bridge:** in Unity, open **MCP → MCP Window** and press **Start Server**. It listens on `127.0.0.1:8080`.
4. **Start the MCP tool server** from the repo root. It serves MCP at `http://127.0.0.1:8000/mcp`.
   ```bash
   python3 Assets/MCP/Editor/Server/server.py
   ```
5. **Register it with Claude Code** (once per machine):
   ```bash
   claude mcp add --transport http unity-mcp http://127.0.0.1:8000/mcp
   ```
   ```bash
   claude mcp list
   ```
   `unity-mcp` should show as **Connected**.
6. **Start the agent** in the repo root:
   ```bash
   claude
   ```

**Smoke test:** ask the agent to list the assets in `Assets/Demo/Models`. If it answers, all three tiers are connected.

### Build a level

Give the agent a brief, for example:

> Design a small tower-defence level in the open scene using only assets from `Assets/Demo/Models`. 9×9 grid, grass theme. One enemy spawn on the west edge, one exit on the east edge, connected by a single winding path with at least two turns.

The planning skill takes over: it asks a few design questions, shows layout options, and waits for your choice. It then writes and reviews a spec in `docs/level-plans/` and waits for your second approval. After that the execution skill builds and validates the level. Review it in the Scene view, use **Undo** if needed, and **save the scene yourself**, because the agent never saves.

To shut down, stop the Python server, press **Stop Server** in the MCP Window, and exit Claude Code.

---

## Tools

| Group | Tools |
|---|---|
| Create and organize (7) | `unity_create_gameobject`, `unity_instantiate_prefab`, `unity_batch_instantiate`, `unity_duplicate`, `unity_rename_gameobject`, `unity_reparent`, `unity_destroy` |
| Inspect (6) | `unity_list_gameobjects`, `unity_hierarchy_tree`, `unity_get_components`, `unity_get_component_summary`, `unity_get_transform_and_bounds`, `unity_screenshot` |
| Modify and validate (6) | `unity_set_transform`, `unity_add_component`, `unity_set_component_property`, `unity_set_object_reference`, `unity_set_environment`, `unity_validate_path` |
| Assets (2) | `unity_find_assets`, `unity_create_material_asset` |

`unity_destroy` is two-step by default. The first call returns a single-use token valid for 30 seconds, and the object is deleted only when the token is sent back.

### Troubleshooting

| Symptom | Fix |
|---|---|
| `UNITY_UNREACHABLE` | Bridge not running. Open **MCP → MCP Window** and press **Start Server** |
| `UNITY_TIMEOUT` | Unity is busy (compiling or importing). Wait until it's idle and retry. The timeout can be changed with the `UNITY_HTTP_TIMEOUT` environment variable |
| `UNITY_BAD_RESPONSE` | Restart the bridge and check the Unity Console for exceptions |
| `UNITY_ERROR` | Unity ran the request and reported a failure (e.g. a missing object). Read the message |
| `FORBIDDEN` | `unity_destroy` called without a valid confirmation token |
| `claude mcp list` not Connected | Python server not running or registered at the wrong address. Remove the entry and add it again |

More bridge and validator quirks are recorded in [`docs/memory/tools.md`](docs/memory/tools.md).

---

## Repository layout

```
Assets/MCP/Editor/Scripts/   Unity bridge (UnityMcpBridgeServer.cs) and MCP Window (EditorMcpWindow.cs)
Assets/MCP/Editor/Server/    Python FastMCP tool server (server.py)
Assets/Demo/                 Asset kits used for testing and evaluation
.claude/skills/              unity-level-planning and unity-level-execution skills
CLAUDE.md, AGENTS.md         Project rules loaded by the agent harness
docs/level-plans/            Approved build specifications
docs/memory/                 Project memory: per-kit facts and tool quirks
docs/design/genres/          Genre-specific design guidance
docs/eval/                   Benchmark briefs, run sheet and baseline rules
```

The workflow is not tied to Claude Code: any harness that speaks MCP can use the tool server, and the skills and rules are plain Markdown.
