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
    primitiveType: Optional[Literal["Cube", "Sphere", "Plane", "Cylinder", "Capsule", "Quad"]] = Field(
        None,
        description=(
            "Create a primitive mesh object. If omitted, creates an empty GameObject. "
            "Only primitives automatically have a MeshRenderer, so materialPath requires primitiveType."
        )
    )
    parentInstanceId: Optional[int] = None
    position: Optional[Vec3] = None
    rotationMode: Literal["euler", "quaternion"] = "euler"
    rotation: Optional[Vec3] = None
    quaternion: Optional[Dict[str, float]] = None  # {"x":..,"y":..,"z":..,"w":..}
    scale: Optional[Vec3] = None
    space: Literal["world", "local"] = "world"
    tag: Optional[str] = Field(None, description="Tag to assign. Must already exist in Project Settings > Tags & Layers.")
    layer: Optional[int] = Field(None, ge=0, le=31, description="Layer index (0-31).")
    materialPath: Optional[str] = Field(
        None,
        description=(
            "Asset path of a Material to assign to the primitive's Renderer "
            "(e.g. 'Assets/Materials/Rock.mat'). Requires primitiveType to be set."
        )
    )
    isActive: bool = Field(True, description="Whether the GameObject is active on creation.")
    selectAfterCreate: bool = False
    undoLabel: str = "MCP Create GameObject"


class RenameGameObjectArgs(BaseModel):
    instanceId: int
    newName: str = Field(..., min_length=1)
    undoLabel: str = "MCP Rename GameObject"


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
    properties: Optional[Dict[str, Any]] = Field(None, description=(
        "Optionally configure the component immediately after adding it. "
        "Keys are property/field names (case-insensitive), values use the same "
        "format as unity_set_component_property's 'properties' dict."
    ))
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
    # Single-property mode
    property: Optional[str] = Field(None, min_length=1, description=(
        "Property or field name (case-insensitive). Use with 'value' to set a single property. "
        "Examples: 'intensity', 'color', 'range', 'fieldOfView', 'mass', 'enabled'."
    ))
    value: Optional[Any] = Field(None, description=(
        "Value for single-property mode. "
        "Scalar: number, bool, string. "
        "Color: {r, g, b, a} with 0-1 range. "
        "Vector2/3/4: {x, y, z, w}. "
        "Enum: string name (e.g. 'Point') or integer index."
    ))
    # Multi-property mode
    properties: Optional[Dict[str, Any]] = Field(None, description=(
        "Set multiple properties in one call. Keys are property/field names (case-insensitive). "
        "Values use the same format as 'value'. Prefer this over repeated single-property calls. "
        "Returns {applied: [...], errors: [...]} so partial success is reported, not failed."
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


class FindAssetsArgs(BaseModel):
    type: Optional[str] = Field(None, description=(
        "Asset type to filter by. Supported: Prefab, Material, Texture2D, AudioClip, "
        "Scene, Script, Mesh, AnimatorController, AnimationClip, PhysicMaterial, "
        "ScriptableObject, Sprite, Font. Omit to search all types."
    ))
    nameContains: Optional[str] = Field(None, description=(
        "Case-insensitive substring matched against the filename (without extension). "
        "Example: 'Rock' matches 'Rock_Large', 'Rock_Small', 'DarkRock'."
    ))
    folders: List[str] = Field(["Assets"], description=(
        "Folders to search in. Narrow this for large projects to avoid hitting the limit. "
        "Example: ['Assets/Prefabs/Environment', 'Assets/Prefabs/Props']"
    ))
    limit: int = Field(25, ge=1, le=500, description=(
        "Max results to return. Default is 25 — raise only if you need more. "
        "If response has truncated=true, narrow with nameContains or a specific folder instead."
    ))
    includeComponents: bool = Field(False, description=(
        "Prefabs only: include root component names in each result. "
        "Helps Claude understand what each prefab does (enemy, platform, pickup, etc.). "
        "Slightly slower due to asset loading."
    ))
    pathsOnly: bool = Field(False, description=(
        "If true, returns a flat array of path strings instead of objects. "
        "Use this when browsing a folder to see what's available — much more token-efficient. "
        "Example response: ['Assets/Prefabs/Tree.prefab', 'Assets/Prefabs/Rock.prefab']"
    ))
    includeSize: bool = Field(False, description=(
        "Prefabs only: include local-space bounds in each result. "
        "Use this when you need to tile or place prefabs precisely — bounds tells you "
        "the exact footprint (center, size, min, max) so you can calculate positions "
        "before instantiating anything. Slightly slower due to asset loading."
    ))


class GetComponentSummaryArgs(BaseModel):
    instanceId: int
    typeName: str = Field(..., min_length=1, description=(
        "Component type name, short (e.g. 'Light') or full (e.g. 'UnityEngine.Light'). "
        "Use unity_get_components to list available components on a GameObject first."
    ))


class CreateMaterialAssetArgs(BaseModel):
    path: str = Field(..., description=(
        "Asset path to save the material, e.g. 'Assets/Materials/Rock.mat'. "
        "Must start with 'Assets/' and end with '.mat'. "
        "Missing parent folders are created automatically."
    ))
    shaderName: str = Field(
        "Universal Render Pipeline/Lit",
        description=(
            "Shader to use. Common options:\n"
            "  URP:      'Universal Render Pipeline/Lit', 'Universal Render Pipeline/Unlit', "
            "'Universal Render Pipeline/Simple Lit'\n"
            "  Built-in: 'Standard', 'Unlit/Color', 'Unlit/Texture'"
        )
    )
    color: Optional[Dict[str, float]] = Field(
        None,
        description="Base color shortcut: {r, g, b, a} in 0-1 range. Sets _BaseColor (URP) or _Color (Standard)."
    )
    properties: Optional[Dict[str, Any]] = Field(
        None,
        description=(
            "Additional shader property overrides keyed by Unity property name.\n"
            "  Floats:    {'_Metallic': 0.8, '_Smoothness': 0.5}\n"
            "  Colors:    {'_EmissionColor': {'r':1,'g':0.5,'b':0,'a':1}}\n"
            "  Textures:  {'_BaseMap': 'Assets/Textures/Rock_Albedo.png', '_BumpMap': 'Assets/Textures/Rock_Normal.png'}\n"
            "Use unity_find_assets(type='Texture2D') to discover valid texture paths. "
            "Unknown property names and missing texture paths are silently skipped."
        )
    )
    overwriteExisting: bool = Field(
        False,
        description="If true, update the material if it already exists at path. If false, returns a 409 error when the asset exists."
    )


class SetEnvironmentArgs(BaseModel):
    skyboxPath: Optional[str] = Field(None, description="Asset path to a skybox Material, e.g. 'Assets/Materials/NightSky.mat'.")
    ambientMode: Optional[Literal["Skybox", "Trilight", "Flat"]] = Field(None, description=(
        "Skybox: ambient derived from skybox. "
        "Trilight: separate sky/equator/ground colors. "
        "Flat: single solid ambient color."
    ))
    ambientIntensity: Optional[float] = Field(None, description="Ambient light intensity multiplier.")
    ambientColor: Optional[Dict[str, float]] = Field(None, description="Flat ambient color {r,g,b,a}. Used when ambientMode=Flat.")
    ambientSkyColor: Optional[Dict[str, float]] = Field(None, description="Sky color {r,g,b,a}. Used when ambientMode=Trilight.")
    ambientEquatorColor: Optional[Dict[str, float]] = Field(None, description="Equator color {r,g,b,a}. Used when ambientMode=Trilight.")
    ambientGroundColor: Optional[Dict[str, float]] = Field(None, description="Ground color {r,g,b,a}. Used when ambientMode=Trilight.")
    fogEnabled: Optional[bool] = None
    fogColor: Optional[Dict[str, float]] = Field(None, description="Fog color {r,g,b,a}.")
    fogMode: Optional[Literal["Linear", "Exponential", "ExponentialSquared"]] = None
    fogDensity: Optional[float] = Field(None, description="Fog density. Used for Exponential and ExponentialSquared modes.")
    fogStartDistance: Optional[float] = Field(None, description="Fog start distance. Used for Linear mode.")
    fogEndDistance: Optional[float] = Field(None, description="Fog end distance. Used for Linear mode.")


class BatchInstanceItem(BaseModel):
    assetPath: str = Field(..., description="Project-relative path to the prefab, e.g. 'Assets/Prefabs/Tile.prefab'.")
    position: Optional[Vec3] = None
    rotation: Optional[Vec3] = None
    scale: Optional[Vec3] = None
    parentInstanceId: Optional[int] = Field(None, description="Overrides global parentInstanceId for this instance only.")


class BatchInstantiateArgs(BaseModel):
    instances: List[BatchInstanceItem] = Field(..., min_length=1)
    parentInstanceId: Optional[int] = Field(None, description="Global parent for all instances. Per-instance parentInstanceId overrides this.")
    undoLabel: str = "MCP Batch Instantiate"


class GetTransformAndBoundsArgs(BaseModel):
    instanceId: int


class ReparentArgs(BaseModel):
    instanceId: int
    newParentInstanceId: Optional[int] = Field(None, description="InstanceId of the new parent. Omit to move to scene root.")
    worldPositionStays: bool = Field(True, description="If True, world position is preserved after reparenting.")
    undoLabel: str = "MCP Reparent"


class InstantiatePrefabArgs(BaseModel):
    assetPath: str = Field(..., description=(
        "Project-relative path to the prefab asset, e.g. 'Assets/Prefabs/Enemy.prefab'. "
        "Use unity_find_assets(type='Prefab') to discover valid paths."
    ))
    parentInstanceId: Optional[int] = Field(None, description="InstanceId of parent GameObject. Omit to place at scene root.")
    position: Optional[Vec3] = None
    rotationMode: Literal["euler", "quaternion"] = "euler"
    rotation: Optional[Vec3] = None
    quaternion: Optional[Dict[str, float]] = None
    scale: Optional[Vec3] = None
    space: Literal["world", "local"] = "world"
    worldPositionStays: bool = Field(True, description="If True, world position is preserved when reparenting.")
    selectAfterCreate: bool = False
    undoLabel: str = "MCP Instantiate Prefab"


class ScreenshotArgs(BaseModel):
    view: Literal["scene", "game"] = Field("scene", description=(
        "'scene' captures the Scene View camera (what the designer sees). "
        "'game' captures Camera.main (what the player sees)."
    ))
    width: int = Field(1920, ge=64, le=3840)
    height: int = Field(1080, ge=64, le=2160)


class ValidatePathArgs(BaseModel):
    groupInstanceId: Optional[int] = Field(None, description=(
        "InstanceId of a parent GameObject — all descendants with geometry are checked. "
        "Provide this or instanceIds, not both."
    ))
    instanceIds: Optional[List[int]] = Field(None, description=(
        "Explicit list of tile instanceIds to check, if not using groupInstanceId."
    ))
    tolerance: float = Field(0.2, description="World-unit tolerance for deciding whether two tiles' bounds are touching.")
    spawnNamePattern: str = Field("spawn", description=(
        "Case-insensitive substring identifying spawn (path entry) tiles by prefab name. "
        "A tile matching this AND not matching exitNamePattern is treated as a spawn."
    ))
    exitNamePattern: str = Field("spawn-end", description=(
        "Case-insensitive substring identifying exit (path end) tiles by prefab name."
    ))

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
    Create a GameObject in one call — primitive or empty, with full transform, tag, layer, material, and active state.
    This is the primary tool for spawning objects; no follow-up calls are needed for basic setup.

    Examples:
    - Spawn a red sphere at (0, 1, 0):
        primitiveType="Sphere", position={x:0,y:1,z:0}, materialPath="Assets/Materials/Red.mat"
    - Spawn an empty parent object:
        name="Level", position={x:0,y:0,z:0}
    - Spawn a platform cube, scaled wide, on the "Ground" layer:
        primitiveType="Cube", scale={x:5,y:0.2,z:5}, layer=8
    - Spawn a disabled checkpoint (to enable later):
        primitiveType="Sphere", tag="Checkpoint", isActive=False

    Returns: { instanceId, name, primitiveType }
    """
    return unity.post("/create_gameobject", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_rename_gameobject(args: RenameGameObjectArgs) -> Dict[str, Any]:
    """
    Rename a GameObject. Fully undoable.
    Returns: { instanceId, oldName, newName }
    """
    return unity.post("/rename_gameobject", json_body=args.model_dump())

@mcp.tool()
def unity_add_component(args: AddComponentArgs) -> Dict[str, Any]:
    """
    Add a component to a GameObject and optionally configure it in one call.

    Examples:
    - Add a Rigidbody with mass and no gravity:
        typeName="Rigidbody", properties={"mass": 5.0, "useGravity": False}
    - Add a Light and set it up fully:
        typeName="Light", properties={"type": "Spot", "intensity": 3.0, "range": 15.0, "color": {"r":1,"g":0.8,"b":0.4,"a":1}}
    - Add a plain AudioSource (configure later):
        typeName="AudioSource"

    Returns: { componentInstanceId, typeName, applied?, errors? }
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
    Set one or more properties/fields on a component using reflection.

    Two modes — use 'properties' dict when setting multiple values (preferred):

    Multi-property mode (use this):
        properties={"intensity": 2.5, "color": {"r":1,"g":0.3,"b":0,"a":1}, "range": 10}
        → Returns {applied: ["intensity","color","range"], errors: []}
        → Partial success: valid properties are applied even if one fails

    Single-property mode (for one-off changes):
        property="intensity", value=2.5

    Supported value types:
    - float / int / bool / string
    - Color      → {"r": 1.0, "g": 0.5, "b": 0.0, "a": 1.0}  (0-1 range)
    - Vector2/3/4 → {"x": 0, "y": 1, "z": 0}
    - Quaternion  → {"x": 0, "y": 0, "z": 0, "w": 1}
    - Enum        → string name ("Point", "Spot") or integer index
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
def unity_find_assets(args: FindAssetsArgs) -> Dict[str, Any]:
    """
    Search the project asset database by type, name, and folder.
    Always call this before unity_instantiate_prefab or unity_set_object_reference
    to discover the correct asset path.

    Examples:
    - All prefabs in the environment folder:
        type="Prefab", folders=["Assets/Prefabs/Environment"]
    - Find a specific material by name:
        type="Material", nameContains="Rock"
    - Find enemy prefabs and see what components they have:
        type="Prefab", nameContains="Enemy", includeComponents=True
    - Find audio clips across two folders:
        type="AudioClip", folders=["Assets/Audio/SFX", "Assets/Audio/Music"]

    Always search narrowly first — use nameContains or a specific subfolder before broadening.
    If you get more than 20 results, your search is too broad; add nameContains to filter further.
    Use pathsOnly=True when browsing to see what's available — saves significant tokens.
    If truncated=True, narrow your search rather than raising the limit.
    Returns: { total, returned, truncated, assets: [{path, name, components?}] } or [path, ...] if pathsOnly=True.
    """
    return unity.post("/find_assets", json_body=args.model_dump(exclude_none=True))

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

@mcp.tool()
def unity_create_material_asset(args: CreateMaterialAssetArgs) -> Dict[str, Any]:
    """
    Create a new Material asset and save it to the project. Missing parent folders
    are created automatically. The material is immediately available for assignment
    via unity_set_object_reference.

    Examples:
    - Solid red URP material:
        path="Assets/Materials/Red.mat",
        color={"r":1,"g":0,"b":0,"a":1}
    - Polished metal:
        path="Assets/Materials/Metal.mat",
        properties={"_Metallic": 1.0, "_Smoothness": 0.9}
    - Emissive glow (set HDR color values > 1 for bloom):
        path="Assets/Materials/Glow.mat",
        color={"r":0,"g":1,"b":0.5,"a":1},
        properties={"_EmissionColor": {"r":0,"g":3,"b":1.5,"a":1}}
    - Unlit flat color:
        path="Assets/Materials/Sky.mat",
        shaderName="Universal Render Pipeline/Unlit",
        color={"r":0.5,"g":0.8,"b":1,"a":1}
    - Update an existing material's color without recreating it:
        path="Assets/Materials/Rock.mat",
        color={"r":0.4,"g":0.3,"b":0.2,"a":1},
        overwriteExisting=True

    Typical workflow:
    1. unity_create_material_asset(path, color, properties) → creates the .mat file
    2. unity_set_object_reference(instanceId, typeName="MeshRenderer",
                                  field="sharedMaterial",
                                  targetAssetPath=path)  → assigns it to an object

    Returns: { ok, path, shaderName }
    """
    return unity.post("/create_material_asset", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_set_environment(args: SetEnvironmentArgs) -> Dict[str, Any]:
    """
    Set scene environment and fog settings in one call. All fields are optional —
    only provided fields are applied.

    Ambient modes:
    - Skybox:   ambient light derived from the skybox (default, most realistic outdoors)
    - Trilight: separate sky/equator/ground colors (good for stylized outdoor scenes)
    - Flat:     single solid ambient color (good for indoor or horror scenes)

    Fog modes:
    - Exponential:        gradual density increase, good for natural outdoor fog
    - ExponentialSquared: faster falloff, denser feel
    - Linear:             precise control via fogStartDistance/fogEndDistance

    Examples:
    - Night scene with dark ambient and fog:
        ambientMode="Flat", ambientColor={r:0.02,g:0.02,b:0.05,a:1},
        fogEnabled=True, fogColor={r:0,g:0,b:0.02,a:1}, fogMode="Exponential", fogDensity=0.03
    - Bright outdoor scene:
        skyboxPath="Assets/Materials/DaySky.mat", ambientMode="Skybox", ambientIntensity=1.2
    - Stylized trilight:
        ambientMode="Trilight",
        ambientSkyColor={r:0.5,g:0.7,b:1,a:1},
        ambientEquatorColor={r:0.3,g:0.3,b:0.3,a:1},
        ambientGroundColor={r:0.1,g:0.08,b:0.05,a:1}

    Returns: { ok, applied: [...field names changed...] }
    """
    return unity.post("/set_environment", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_batch_instantiate(args: BatchInstantiateArgs) -> Dict[str, Any]:
    """
    Instantiate multiple prefabs in a single call. Use this instead of repeated
    unity_instantiate_prefab calls — far more efficient for tiling, path laying,
    or any placement of multiple objects.

    Each instance returns its bounds immediately so you can reason about the
    result spatially without follow-up calls.

    Typical tiling workflow:
    1. unity_find_assets(type="Prefab", includeSize=True) → know bounds before placing
    2. Plan all positions from bounds.size in one pass
    3. unity_batch_instantiate([...])                     → place everything at once

    Error handling: per-instance failures are recorded in 'errors' with their index.
    Valid instances are still spawned. One Ctrl+Z undoes the entire batch.

    Returns: { succeeded, failed, instances: [{index, instanceId, name, bounds}], errors: [{index, error}] }
    """
    return unity.post("/batch_instantiate", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_get_transform_and_bounds(args: GetTransformAndBoundsArgs) -> Dict[str, Any]:
    """
    Get world-space transform and AABB bounds for a GameObject.
    This is the primary tool for spatial reasoning in level design.

    All values are world-space:
    - position: transform.position
    - rotation: transform.eulerAngles
    - scale:    transform.lossyScale (accounts for parent scaling)

    Bounds encapsulates all child Renderers (falls back to Colliders, null if no geometry):
    - center: world-space center of the object's geometry
    - size:   world-space width/height/depth
    - min/max: world-space corners — use these directly for placement math

    Common placement patterns:
    - Stack B on top of A:   B.position.y = A.bounds.max.y + (B.bounds.size.y / 2)
    - Gap between A and B:   B.bounds.min.x - A.bounds.max.x
    - Check overlap:         A.bounds.max.x > B.bounds.min.x (and other axes)
    - Center B over A:       B.position.x = A.bounds.center.x

    Returns: { instanceId, name, transform: {position, rotation, scale}, bounds: {center, size, min, max} | null }
    """
    return unity.get("/transform_and_bounds", params=args.model_dump())

@mcp.tool()
def unity_reparent(args: ReparentArgs) -> Dict[str, Any]:
    """
    Move a GameObject to a different parent in the hierarchy. Fully undoable.
    Omit newParentInstanceId to move the object to the scene root.

    Examples:
    - Group scattered trees under an Environment parent:
        instanceId=<tree_id>, newParentInstanceId=<environment_id>
    - Move object to scene root:
        instanceId=<object_id>  (no newParentInstanceId)

    Returns: { instanceId, name, newParent }
    """
    return unity.post("/reparent", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_instantiate_prefab(args: InstantiatePrefabArgs) -> Dict[str, Any]:
    """
    Instantiate a prefab into the active scene, preserving its prefab connection.
    Use unity_find_assets(type='Prefab') first to get the asset path.

    Unlike unity_create_gameobject, this preserves the prefab link so future
    prefab edits propagate to all instances automatically.

    Examples:
    - Place an enemy at a specific position:
        assetPath="Assets/Prefabs/Enemy.prefab", position={x:0,y:0,z:5}
    - Spawn a UI panel under a Canvas parent:
        assetPath="Assets/Prefabs/UI/HealthBar.prefab", parentInstanceId=<canvas id>
    - Place a rock with custom scale:
        assetPath="Assets/Prefabs/Props/Rock.prefab", position={x:3,y:0,z:1}, scale={x:2,y:2,z:2}

    Typical workflow:
    1. unity_find_assets(type="Prefab", nameContains="Enemy") → get assetPath
    2. unity_instantiate_prefab(assetPath=..., position=...)  → spawn it, get instanceId
    3. unity_set_component_property(instanceId, ...)          → configure components

    Returns: { instanceId, name, assetPath }
    """
    return unity.post("/instantiate_prefab", json_body=args.model_dump(exclude_none=True))

@mcp.tool()
def unity_validate_path(args: ValidatePathArgs) -> Dict[str, Any]:
    """
    Check whether a set of placed tiles forms a correctly connected path, using each
    tile's prefab name (open-edge suffix, e.g. 'tile-corner-large-S_E', '_nopath') and
    its actual world rotation and bounds — no screenshot needed.

    Checks performed:
    - Each tile's local open edges are rotated into world space from its real Y rotation.
    - Every open edge must touch a neighbor tile (found via real bounds, not a fixed grid
      size) whose matching opposite edge is also open.
    - Ambiguous touches (more than one candidate neighbor) are flagged, not silently resolved.
    - Every spawn tile must reach at least one exit tile via the confirmed connections;
      every exit tile must be reachable from at least one spawn (no orphaned exits).
    - A tile rotated off a 90-degree step is flagged directly rather than silently rounded —
      this applies to every tile with geometry, not just ones with a recognized path suffix,
      since a misrotated prop/ground tile is a real placement bug too.
    - A tile whose scale isn't 1:1:1 is flagged directly — grid tiles must not be scaled,
      since the connectivity math assumes a 1x1 footprint. Also applies to every tile.
    - Elevation tiles (name carries a "ramp<dirs>" token, e.g. 'tile-slope-rampN-nopath',
      'tile-corner-outer-rampN_E-nopath', 'tile-straight-slope-rampN-N_S') are checked
      against their actual mesh: every declared ramp edge, rotated into world space, must be
      lower than the tile centre (catches a mislabelled asset — a correctly named one passes at
      any rotation since the mesh rotates with it), and the visible surface must be continuous
      across every edge that touches another tile in the checked set (catches a wrong rotation:
      a corner or slope that doesn't meet its neighbours, reported from both sides). An edge nothing touches
      is reported as a warning, not a failure — validate a plateau together with its
      surrounding ground/top tiles to cover every seam.

    Tiles whose prefab name has no recognized suffix (not a path tile) are simply treated as
    having no edges to check — not a failure, not a warning, since most of a level's tiles
    (ground, props, towers) are never meant to carry a direction suffix in the first place.

    Objects with no prefab connection at all (raw primitives, empty organizational GameObjects —
    e.g. a background plane made via unity_create_gameobject) are skipped entirely, checks and
    all. Everything this tool is meant to police is created via unity_instantiate_prefab /
    unity_batch_instantiate, which always preserves a real prefab link; a missing link is a
    reliable, structural signal that an object was never meant to be a grid tile, with no name
    matching involved.

    Returns: { passed, failures: [{tileInstanceId, prefabName?, position?, direction?, reason, ...}], warnings: [...] }
    """
    return unity.post("/validate_path", json_body=args.model_dump(exclude_none=True))

if __name__ == "__main__":
    # Minimal: expose MCP over streamable HTTP (good for Inspector and most clients).
    mcp.run(transport="streamable-http")
