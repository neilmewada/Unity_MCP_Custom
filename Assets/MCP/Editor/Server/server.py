from __future__ import annotations

import os
import time
import secrets
from typing import Any, Literal, Optional, Dict, List

import httpx
from pydantic import BaseModel, Field
from mcp.server.fastmcp import FastMCP

# ----------------------------
# Config
# ----------------------------

UNITY_BASE_URL = "http://127.0.0.1:8080"
HTTP_TIMEOUT_S = float(os.environ.get("UNITY_HTTP_TIMEOUT", "5.0"))


mcp = FastMCP("Unity MCP Tools", json_response=True)

# ----------------------------
# Utilities: response envelope
# ----------------------------

def _meta() -> Dict[str, Any]:
    return {
        "timestamp": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "activeScene": None,  # optionally fill if Unity returns it
    }


def ok(result: Any, **meta_overrides: Any) -> Dict[str, Any]:
    m = _meta()
    m.update(meta_overrides)
    return {"ok": True, "result": result, "meta": m}


def err(code: str, message: str, details: Any | None = None, **meta_overrides: Any) -> Dict[str, Any]:
    m = _meta()
    m.update(meta_overrides)
    payload: Dict[str, Any] = {"ok": False, "error": {"code": code, "message": message}}
    if details is not None:
        payload["error"]["details"] = details
    payload["meta"] = m
    return payload

# ----------------------------
# HTTP client wrapper
# ----------------------------

class UnityClient:
    def __init__(self, base_url: str, token: str, timeout_s: float) -> None:
        self.base_url = base_url.rstrip("/")
        self.token = token
        self.timeout = httpx.Timeout(timeout_s)

    def _headers(self) -> Dict[str, str]:
        # Match your Unity Bridge auth header name
        h: Dict[str, str] = {"Content-Type": "application/json"}
        if self.token:
            h["X-MCP-TOKEN"] = self.token
        return h

    def get(self, path: str, params: Dict[str, Any] | None = None) -> Dict[str, Any]:
        url = f"{self.base_url}{path}"
        try:
            with httpx.Client(timeout=self.timeout) as c:
                r = c.get(url, params=params, headers=self._headers())
            return self._handle_response(r)
        except httpx.ConnectError as e:
            return err("UNITY_UNREACHABLE", f"Cannot connect to Unity bridge at {self.base_url}. Make sure the MCP server is running in the Unity Editor (open the MCP Bridge EditorWindow and click Start Server), then try again.", {"exception": str(e)})
        except httpx.TimeoutException as e:
            return err("UNITY_TIMEOUT", "Unity bridge request timed out.", {"exception": str(e)})
        except Exception as e:
            return err("INTERNAL", "Unexpected error calling Unity bridge.", {"exception": str(e)})

    def post(self, path: str, json_body: Dict[str, Any]) -> Dict[str, Any]:
        url = f"{self.base_url}{path}"
        try:
            with httpx.Client(timeout=self.timeout) as c:
                r = c.post(url, json=json_body, headers=self._headers())
            return self._handle_response(r)
        except httpx.ConnectError as e:
            return err("UNITY_UNREACHABLE", f"Cannot connect to Unity bridge at {self.base_url}. Make sure the MCP server is running in the Unity Editor (open the MCP Bridge EditorWindow and click Start Server), then try again.", {"exception": str(e)})
        except httpx.TimeoutException as e:
            return err("UNITY_TIMEOUT", "Unity bridge request timed out.", {"exception": str(e)})
        except Exception as e:
            return err("INTERNAL", "Unexpected error calling Unity bridge.", {"exception": str(e)})

    def _handle_response(self, r: httpx.Response) -> Dict[str, Any]:
        # Expect JSON from Unity bridge
        text = r.text
        try:
            data = r.json()
        except Exception:
            # Unity didn't return JSON; surface it
            return err("UNITY_BAD_RESPONSE", "Unity bridge returned non-JSON response.", {"status": r.status_code, "body": text})

        # If Unity already uses the ok/error envelope, pass-through
        if isinstance(data, dict) and "ok" in data:
            return data

        # Otherwise, wrap Unity JSON in ok() on 2xx, error on others
        if 200 <= r.status_code < 300:
            return ok(data)
        else:
            return err("UNITY_ERROR", "Unity bridge returned an error status.", {"status": r.status_code, "body": data})


unity = UnityClient(UNITY_BASE_URL, "", HTTP_TIMEOUT_S)


# ----------------------------
# Destroy confirmation storage
# ----------------------------

# For MVP: in-memory tokens, expire quickly.
# Key: confirmToken -> {"instanceId": int, "expiresAt": epochSeconds}
_destroy_tokens: Dict[str, Dict[str, Any]] = {}

def _issue_destroy_token(instance_id: int, ttl_s: int = 30) -> Dict[str, Any]:
    token = secrets.token_urlsafe(16)
    _destroy_tokens[token] = {"instanceId": instance_id, "expiresAt": time.time() + ttl_s}
    return {"confirmToken": token, "expiresInSeconds": ttl_s}

def _consume_destroy_token(token: str, instance_id: int) -> bool:
    info = _destroy_tokens.get(token)
    if not info:
        return False
    if time.time() > float(info["expiresAt"]):
        _destroy_tokens.pop(token, None)
        return False
    if int(info["instanceId"]) != int(instance_id):
        return False
    _destroy_tokens.pop(token, None)
    return True

# ----------------------------
# Schemas (Pydantic)
# ----------------------------

class Vec3(BaseModel):
    x: float
    y: float
    z: float


class ListScenesArgs(BaseModel):
    scope: Literal["build_settings", "assets", "both"] = "build_settings"
    includeActive: bool = True


class OpenSceneArgs(BaseModel):
    scenePath: str = Field(..., min_length=1)
    mode: Literal["single", "additive"] = "single"
    saveModified: Literal["prompt", "save", "discard"] = "prompt"


class NameFilter(BaseModel):
    match: Literal["exact", "contains", "regex"] = "contains"
    value: str = Field(..., min_length=1)


class ListGameObjectsArgs(BaseModel):
    scene: Literal["active", "all_loaded"] = "active"
    name: Optional[NameFilter] = None
    pathPrefix: Optional[str] = None
    tag: Optional[str] = None
    layer: Optional[int] = None
    isActiveInHierarchy: Optional[bool] = None
    hasComponents: Optional[List[str]] = None
    limit: int = Field(200, ge=1, le=2000)
    includePaths: bool = True


class HierarchyTreeArgs(BaseModel):
    rootInstanceId: Optional[int] = None
    includeInactive: bool = True
    maxDepth: int = Field(64, ge=1, le=256)
    includeComponents: bool = False


class GetComponentsArgs(BaseModel):
    instanceId: int
    includeTransform: bool = True
    includeDisabled: bool = True


class CreateGameObjectArgs(BaseModel):
    name: str = Field("New GameObject", min_length=1)
    parentInstanceId: Optional[int] = None
    position: Optional[Vec3] = None
    rotationMode: Literal["euler", "quaternion"] = "euler"
    rotation: Optional[Vec3] = None
    quaternion: Optional[Dict[str, float]] = None  # {"x":..,"y":..,"z":..,"w":..}
    scale: Optional[Vec3] = None
    space: Literal["world", "local"] = "world"
    selectAfterCreate: bool = False
    undoLabel: str = "MCP Create GameObject"


class DuplicateArgs(BaseModel):
    instanceId: int
    newParentInstanceId: Optional[int] = None
    selectAfterDuplicate: bool = False
    undoLabel: str = "MCP Duplicate"


class DestroyArgs(BaseModel):
    instanceId: int
    mode: Literal["undoable", "immediate"] = "undoable"
    requireConfirm: bool = True
    confirmToken: Optional[str] = None
    undoLabel: str = "MCP Destroy"


class AddComponentArgs(BaseModel):
    instanceId: int
    typeName: str = Field(..., min_length=1)
    allowMultiple: bool = True
    undoLabel: str = "MCP Add Component"


class SetTransformArgs(BaseModel):
    instanceId: int
    position: Optional[Vec3] = None
    rotationMode: Literal["euler", "quaternion"] = "euler"
    rotation: Optional[Vec3] = None
    quaternion: Optional[Dict[str, float]] = None
    scale: Optional[Vec3] = None
    space: Literal["world", "local"] = "world"
    undoLabel: str = "MCP Set Transform"


class SetComponentPropertyArgs(BaseModel):
    instanceId: int
    typeName: str = Field(..., min_length=1, description=(
        "Component type name, short (e.g. 'Light') or full (e.g. 'UnityEngine.Light'). "
        "Use unity_get_components to find the exact name."
    ))
    property: str = Field(..., min_length=1, description=(
        "Property or field name on the component (case-insensitive). "
        "Examples: 'intensity', 'color', 'range', 'fieldOfView', 'mass', 'enabled'."
    ))
    value: Any = Field(..., description=(
        "Value to set. Scalar types: number, bool, string. "
        "Color: {r, g, b, a} with 0-1 range. "
        "Vector2/3/4: {x, y, z, w}. "
        "Enum: string name (e.g. 'Point') or integer index."
    ))
    undoLabel: str = "MCP Set Property"


class SetObjectReferenceArgs(BaseModel):
    instanceId: int = Field(..., description="InstanceId of the GameObject that owns the component.")
    typeName: str = Field(..., min_length=1, description="Component type name (e.g. 'EnemyAI', 'Camera').")
    field: str = Field(..., min_length=1, description=(
        "Name of the field or property to assign (case-insensitive). "
        "Use unity_get_component_summary to discover available reference fields."
    ))
    targetInstanceId: Optional[int] = Field(None, description=(
        "InstanceId of the scene object to assign. Preferred method — use this when "
        "Claude already knows the target's instanceId from a previous tool call."
    ))
    targetAssetPath: Optional[str] = Field(None, description=(
        "Project-relative asset path for assigning assets not in the scene "
        "(e.g. 'Assets/Audio/Gunshot.wav', 'Assets/Materials/Wood.mat'). "
        "Use this for AudioClips, Materials, Textures, Prefabs, etc."
    ))
    targetName: Optional[str] = Field(None, description=(
        "Find target by GameObject name in the active scene (first match). "
        "Use only as a fallback when instanceId is not available."
    ))
    undoLabel: str = "MCP Set Object Reference"


class GetComponentSummaryArgs(BaseModel):
    instanceId: int
    typeName: str = Field(..., min_length=1, description=(
        "Component type name, short (e.g. 'Light') or full (e.g. 'UnityEngine.Light'). "
        "Use unity_get_components to list available components on a GameObject first."
    ))


class ScreenshotArgs(BaseModel):
    view: Literal["scene", "game"] = Field("scene", description=(
        "'scene' captures the Scene View camera (what the designer sees). "
        "'game' captures Camera.main (what the player sees)."
    ))
    width: int = Field(1920, ge=64, le=3840)
    height: int = Field(1080, ge=64, le=2160)

@mcp.tool()
def unity_list_gameobjects(args: ListGameObjectsArgs) -> Dict[str, Any]:
    """
    List game objects with filters (flat list).
    """
    # Unity endpoint: GET /gameobjects with query params
    # Flatten name filter into params
    params = args.model_dump(exclude_none=True)
    if "name" in params and isinstance(params["name"], dict):
        nf = params.pop("name")
        params["nameMatch"] = nf["match"]
        params["nameValue"] = nf["value"]
    return unity.get("/gameobjects", params=params)

@mcp.tool()
def unity_destroy(args: DestroyArgs) -> Dict[str, Any]:
    """
    Destroy a GameObject (undoable by default). If requireConfirm=true,
    caller must supply confirmToken from prior response.
    """
    if args.requireConfirm:
        if not args.confirmToken:
            # Issue token locally; client calls again with confirmToken
            details = _issue_destroy_token(args.instanceId, ttl_s=30)
            return err(
                "FORBIDDEN",
                "Destructive action requires confirmation. Re-run with confirmToken.",
                details,
            )

        if not _consume_destroy_token(args.confirmToken, args.instanceId):
            return err(
                "FORBIDDEN",
                "Invalid or expired confirmToken. Call again without confirmToken to obtain a new one.",
            )

    return unity.post("/destroy", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_create_gameobject(args: CreateGameObjectArgs) -> Dict[str, Any]:
    """
    Create a GameObject (optionally parented) and set its transform.
    """
    return unity.post("/create_gameobject", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_add_component(args: AddComponentArgs) -> Dict[str, Any]:
    """
    Add a component by typeName to a GameObject.
    """
    return unity.post("/add_component", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_set_transform(args: SetTransformArgs) -> Dict[str, Any]:
    """
    Set transform position/rotation/scale. Only provided fields are applied.
    """
    return unity.post("/set_transform", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_set_component_property(args: SetComponentPropertyArgs) -> Dict[str, Any]:
    """
    Set any property or public field on a component using reflection.

    Supported value types:
    - float / int / bool / string
    - Color  →  {"r": 1.0, "g": 0.5, "b": 0.0, "a": 1.0}   (0-1 range)
    - Vector2 / Vector3 / Vector4  →  {"x": 0, "y": 1, "z": 0}
    - Quaternion  →  {"x": 0, "y": 0, "z": 0, "w": 1}
    - Enum  →  string name ("Point", "Spot") or integer index

    Common examples:
    - Light intensity:   typeName="Light",  property="intensity", value=2.5
    - Light color:       typeName="Light",  property="color",     value={"r":1,"g":0.3,"b":0,"a":1}
    - Light type:        typeName="Light",  property="type",      value="Spot"
    - Camera FOV:        typeName="Camera", property="fieldOfView", value=75
    - Rigidbody mass:    typeName="Rigidbody", property="mass",   value=5.0
    - AudioSource vol:   typeName="AudioSource", property="volume", value=0.8
    - Any MonoBehaviour public field: typeName="MyScript", property="speed", value=10
    """
    return unity.post("/set_component_property", json_body=args.model_dump())

@mcp.tool()
def unity_hierarchy_tree(args: HierarchyTreeArgs) -> Dict[str, Any]:
    """
    Get the scene hierarchy as a nested tree.
    - No rootInstanceId: returns the full active scene tree.
    - With rootInstanceId: returns only the subtree rooted at that GameObject.
    - includeComponents=true adds a list of component type names to each node.
    """
    return unity.get("/hierarchy_tree", params=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_duplicate(args: DuplicateArgs) -> Dict[str, Any]:
    """
    Duplicate a GameObject. The duplicate keeps the same parent as the original
    unless newParentInstanceId is provided. Returns the new instanceId and name.
    """
    return unity.post("/duplicate", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_get_components(args: GetComponentsArgs) -> Dict[str, Any]:
    """
    Get all components on a GameObject. Returns typeName and instanceId for each
    component, plus enabled state for Behaviours, Renderers, and Colliders.
    """
    return unity.get("/get_components", params=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_set_object_reference(args: SetObjectReferenceArgs) -> Dict[str, Any]:
    """
    Assign a UnityEngine.Object reference to a serialized field on a component.
    Use this for fields that hold GameObjects, Components, or Assets — anything
    that unity_set_component_property cannot handle.

    Auto-coercion: you don't need to pass the exact type. If the field expects a
    Camera but you pass the Camera's parent GameObject instanceId, the server will
    automatically call GetComponent<Camera>() for you. Similarly, if the field
    expects a GameObject but you pass a Component's instanceId, the server uses
    .gameObject automatically.

    To CLEAR a reference (set to null): omit targetInstanceId, targetAssetPath,
    and targetName entirely.

    Common examples:
    - Wire player to enemy AI:   field="playerTransform", targetInstanceId=<player id>
    - Assign audio clip:         field="shootSound", targetAssetPath="Assets/Audio/Gun.wav"
    - Assign material:           field="material", targetAssetPath="Assets/Materials/Metal.mat"
    - Set camera reference:      field="mainCamera", targetInstanceId=<camera GO id>
    - Clear a reference:         field="target"  (no target fields)

    Typical workflow:
    1. unity_get_component_summary(instanceId, typeName) → find reference field names
    2. unity_set_object_reference(...)                   → assign the reference
    """
    return unity.post("/set_object_reference", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_get_component_summary(args: GetComponentSummaryArgs) -> Dict[str, Any]:
    """
    Get all readable properties and public fields of a specific component, with their
    current values. This is the equivalent of reading the Unity Inspector for that component.

    Use this to:
    - Discover what properties/fields exist on any component (including custom MonoBehaviours)
    - Read current values before making relative adjustments ("increase intensity by 50%")
    - Diagnose why an object looks or behaves a certain way

    Each entry in 'properties' contains:
    - name:     property or field name (pass directly to unity_set_component_property)
    - type:     C# type name (Single=float, Color, Vector3, Boolean, enum name, etc.)
    - writable: whether it can be set via unity_set_component_property
    - value:    current value (scalars as numbers/bools, Color/Vector as objects, enums as strings)

    Typical workflow:
    1. unity_get_components(instanceId)              → find component type names
    2. unity_get_component_summary(instanceId, type) → see all properties + current values
    3. unity_set_component_property(...)             → set what needs changing
    """
    return unity.get("/component_summary", params=args.model_dump())

@mcp.tool()
def unity_screenshot(args: ScreenshotArgs) -> Dict[str, Any]:
    """
    Capture a screenshot of the Unity Editor and return the absolute file path.

    IMPORTANT: After calling this tool, immediately read the returned 'path' using
    your file-read capability to view the image and analyze the scene visually.
    Use this before and after making artistic changes (lighting, materials, layout)
    to verify the result looks correct.

    - view="scene"  →  Scene View camera (what the designer sees, recommended for art work)
    - view="game"   →  Camera.main (what the player sees in-game)

    Screenshots are saved to <ProjectRoot>/MCPScreenshots/ and are NOT imported into Unity.

    Typical artistic workflow:
    1. unity_screenshot()                          → see current state
    2. unity_set_component_property(Light, color)  → adjust lighting
    3. unity_screenshot()                          → verify the result
    4. Iterate until satisfied
    """
    result = unity.post("/screenshot", json_body=args.model_dump())
    return result

if __name__ == "__main__":
    # Minimal: expose MCP over streamable HTTP (good for Inspector and most clients).
    mcp.run(transport="streamable-http")
