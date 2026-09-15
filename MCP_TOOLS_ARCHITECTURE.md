# MCP Tools Architecture — `server.py`

## Overview

`server.py` is a Python [FastMCP](https://github.com/jlowin/fastmcp) server that bridges an AI agent (Claude) to the Unity Editor. It exposes a set of typed tools over the MCP protocol. Each tool translates its arguments into HTTP requests forwarded to a local Unity HTTP bridge running at `http://127.0.0.1:8080`.

```
Claude (MCP client)
      │  MCP protocol (streamable-HTTP)
      ▼
 server.py  (FastMCP server)
      │  HTTP  (httpx)
      ▼
Unity Editor bridge  :8080
      │
      ▼
Unity C# API (scene, hierarchy, assets, renderer…)
```

---

## Layers

### 1. Transport & Server

```python
mcp = FastMCP("Unity MCP Tools", json_response=True)
mcp.run(transport="streamable-http")
```

FastMCP registers every `@mcp.tool()` function and exposes them over the MCP streamable-HTTP transport. Claude calls tools by name; FastMCP deserialises the arguments, calls the function, and returns the result.

---

### 2. Response Envelope

All tool return values use a uniform `ok / err` envelope:

```python
ok(result, **meta_overrides)
# → {"ok": True, "result": ..., "meta": {"timestamp": "...", "activeScene": None}}

err(code, message, details=None, **meta_overrides)
# → {"ok": False, "error": {"code": ..., "message": ..., "details"?: ...}, "meta": {...}}
```

The Unity bridge may itself return this envelope. `_handle_response()` in `UnityClient` passes those through unchanged; plain JSON from Unity is wrapped in `ok()` on 2xx, or `err()` on non-2xx.

---

### 3. HTTP Client — `UnityClient`

A thin `httpx`-based wrapper with two public methods:

| Method | HTTP verb | Used for |
|--------|-----------|----------|
| `get(path, params)` | GET | Read-only queries (hierarchy, assets, transforms) |
| `post(path, json_body)` | POST | Mutations (create, destroy, set properties) |

Both methods handle three error classes before the response reaches a tool:

| Exception | Error code |
|-----------|------------|
| `ConnectError` | `UNITY_UNREACHABLE` |
| `TimeoutException` | `UNITY_TIMEOUT` |
| Any other | `INTERNAL` |

A single `UnityClient` instance (`unity`) is shared by all tools.

---

### 4. Destroy Confirmation — Two-Phase Token

Destroying a GameObject is irreversible (in `immediate` mode). A built-in two-phase confirmation prevents accidental deletion:

1. **First call** — no `confirmToken`: the server mints a short-lived token (30 s TTL, `secrets.token_urlsafe`) and returns `FORBIDDEN` with the token.
2. **Second call** — caller echoes the token back; `_consume_destroy_token` validates instance ID and expiry, then forwards the destroy to Unity.

Tokens are stored in a module-level dict (`_destroy_tokens`) and consumed on first use.

---

### 5. Pydantic Schemas

Every tool's input is a `pydantic.BaseModel` subclass. This gives:

- **Type coercion** — Claude sends JSON; Pydantic validates and converts it.
- **Default values** — sensible defaults so Claude only needs to supply what changes.
- **Inline documentation** — `Field(description=...)` annotations feed directly into the MCP tool schema Claude receives, keeping prompts and schema in sync.

Key shared primitives:

| Schema | Purpose |
|--------|---------|
| `Vec3` | `{x, y, z}` position / rotation / scale |
| `NameFilter` | Flexible name matching (`exact`, `contains`, `regex`) |
| `BatchInstanceItem` | One entry in a batch-instantiate list |

---

### 6. Tool Catalogue

Tools are grouped by their primary concern:

#### Scene & Hierarchy

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_list_gameobjects` | GET `/gameobjects` | Flat list with filters (name, tag, layer, component type) |
| `unity_hierarchy_tree` | GET `/hierarchy_tree` | Nested tree view; optional component names per node |
| `unity_get_components` | GET `/get_components` | All components on a GameObject |
| `unity_get_component_summary` | GET `/component_summary` | All properties + current values (Inspector equivalent) |
| `unity_get_transform_and_bounds` | GET `/transform_and_bounds` | World-space transform + AABB bounds |

#### GameObject Lifecycle

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_create_gameobject` | POST `/create_gameobject` | Create empty or primitive; full transform, tag, layer, material in one call |
| `unity_instantiate_prefab` | POST `/instantiate_prefab` | Instantiate a prefab (preserves prefab link) |
| `unity_batch_instantiate` | POST `/batch_instantiate` | Place multiple prefabs in one call; returns bounds per instance |
| `unity_duplicate` | POST `/duplicate` | Duplicate any GameObject |
| `unity_rename_gameobject` | POST `/rename_gameobject` | Rename a GameObject |
| `unity_destroy` | POST `/destroy` | Two-phase confirmed destroy |
| `unity_reparent` | POST `/reparent` | Move to a different parent |

#### Component & Property Editing

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_add_component` | POST `/add_component` | Add a component and optionally configure it immediately |
| `unity_set_transform` | POST `/set_transform` | Set position / rotation / scale |
| `unity_set_component_property` | POST `/set_component_property` | Set scalar, Color, Vector, or Enum properties via reflection |
| `unity_set_object_reference` | POST `/set_object_reference` | Assign a `UnityEngine.Object` reference field (auto-coerces GO ↔ Component) |

#### Assets

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_find_assets` | POST `/find_assets` | Search asset database by type, name, folder; optionally returns bounds or components |
| `unity_create_material_asset` | POST `/create_material_asset` | Create or update a `.mat` file with shader, color, and property overrides |

#### Environment

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_set_environment` | POST `/set_environment` | Skybox, ambient mode/color, fog — all in one call |

#### Validation

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_validate_path` | POST `/validate_path` | Check tile-path connectivity from prefab name suffixes + real transforms/bounds — structured pass/fail, no screenshot |

#### Capture

| Tool | HTTP | Description |
|------|------|-------------|
| `unity_screenshot` | POST `/screenshot` | Capture Scene or Game view; returns file path for Claude to read |

---

### 7. Data Flow — End to End

```
Claude calls unity_batch_instantiate(instances=[...])
  │
  └─► FastMCP deserialises JSON → BatchInstantiateArgs (Pydantic)
        │
        └─► unity_batch_instantiate(args) called
              │
              └─► unity.post("/batch_instantiate", args.model_dump(exclude_none=True))
                    │
                    ├─► httpx POST http://127.0.0.1:8080/batch_instantiate
                    │       (with X-MCP-TOKEN header if configured)
                    │
                    └─► _handle_response(r)
                          ├── Unity returned ok/err envelope → pass-through
                          ├── 2xx plain JSON              → wrap in ok()
                          └── non-2xx / bad JSON          → wrap in err()
                                │
                                └─► returned to Claude as JSON
```

---

### 8. Configuration

| Variable | Default | Purpose |
|----------|---------|---------|
| `UNITY_BASE_URL` | `http://127.0.0.1:8080` | Unity bridge address |
| `UNITY_HTTP_TIMEOUT` env var | `5.0` s | Per-request timeout |

Authentication is via an `X-MCP-TOKEN` header on every request. The token is passed into `UnityClient` at construction; in the current codebase it is set to an empty string (`unity = UnityClient(UNITY_BASE_URL, "", HTTP_TIMEOUT_S)`), meaning auth is effectively disabled unless overridden.
