using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public class UnityMcpBridgeServer
{
    static UnityMcpBridgeServer _instance;

    public static UnityMcpBridgeServer GetOrCreate() => _instance ??= new UnityMcpBridgeServer();

    readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();
    readonly ConcurrentQueue<string> _logs = new ConcurrentQueue<string>();

    HttpListener _listener;
    Thread _thread;
    volatile bool _running;

    string _baseUrl;

    public bool IsRunning => _running;
    public string BaseUrl => _baseUrl ?? "http://127.0.0.1:????/";

    public void Start(int port)
    {
        var host = "127.0.0.1";
        var prefix = $"http://{host}:{port}/";

        _listener = new HttpListener();
        _listener.Prefixes.Add(prefix);
        _listener.Start();

        _baseUrl = $"http://127.0.0.1:{port}/";
        _running = true;

        _thread = new Thread(ListenLoop) { IsBackground = true, Name = "UnityMcpHttpServer" };
        _thread.Start();
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;

        try { _listener?.Stop(); } catch { }
        try { _listener?.Close(); } catch { }

        _listener = null;
        _thread = null;

        Log("Server stopped.");
    }

    public void PumpMainThread()
    {
        while (_mainThread.TryDequeue(out var a))
        {
            try { a.Invoke(); }
            catch (Exception e) { Log("Main-thread error: " + e.Message); }
        }
    }

    void ListenLoop()
    {
        Log("Listener thread started.");
        while (_running)
        {
            HttpListenerContext ctx = null;
            try
            {
                ctx = _listener.GetContext();
            }
            catch (Exception)
            {
                if (_running) Log("Listener error (GetContext).");
                break;
            }

            ThreadPool.QueueUserWorkItem(_ => SafeHandle(ctx));
        }

        Log("Listener thread exited.");
    }

    public void Log(string message)
    {
        Debug.Log($"[{DateTime.Now:HH:mm:ss}] [MCPServer] {message}");
        _logs.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}");
        while (_logs.Count > 1000) _logs.TryDequeue(out _);
    }

    void SafeHandle(HttpListenerContext ctx)
    {
        try
        {
            var path = ctx.Request.Url.AbsolutePath.Trim('/');

            // ── GET /gameobjects ──────────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "GET" && path == "gameobjects")
            {
                var qs = ctx.Request.QueryString;

                string nameMatch = qs["nameMatch"] ?? "contains";
                string nameValue = qs["nameValue"];
                string pathPrefix = qs["pathPrefix"];
                string tag = qs["tag"];

                int? layer = null;
                if (int.TryParse(qs["layer"], out var layerVal)) layer = layerVal;

                bool? isActive = null;
                if (bool.TryParse(qs["isActiveInHierarchy"], out var activeVal)) isActive = activeVal;

                int limit = 200;
                if (int.TryParse(qs["limit"], out var limitVal)) limit = Mathf.Clamp(limitVal, 1, 2000);

                bool includePaths = true;
                if (bool.TryParse(qs["includePaths"], out var includePathsVal)) includePaths = includePathsVal;

                string hasComponentsRaw = qs["hasComponents"];
                string[] requiredComponentTypeNames = null;
                if (!string.IsNullOrWhiteSpace(hasComponentsRaw))
                    requiredComponentTypeNames = hasComponentsRaw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

                string GetPath(GameObject go)
                {
                    if (!includePaths) return null;
                    var sbPath = new StringBuilder();
                    var t = go.transform;
                    while (t != null) { sbPath.Insert(0, "/" + t.name); t = t.parent; }
                    return sbPath.ToString();
                }

                bool NameMatches(string goName)
                {
                    if (string.IsNullOrEmpty(nameValue)) return true;
                    if (nameMatch == "exact") return string.Equals(goName, nameValue, StringComparison.Ordinal);
                    if (nameMatch == "regex")
                    {
                        try { return System.Text.RegularExpressions.Regex.IsMatch(goName, nameValue); }
                        catch { return false; }
                    }
                    return goName != null && goName.IndexOf(nameValue, StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool HasRequiredComponents(GameObject go)
                {
                    if (requiredComponentTypeNames == null || requiredComponentTypeNames.Length == 0) return true;
                    foreach (var tn in requiredComponentTypeNames)
                    {
                        var trimmed = tn.Trim();
                        if (string.IsNullOrEmpty(trimmed)) continue;
                        var type = ResolveType(trimmed);
                        if (type == null || go.GetComponent(type) == null) return false;
                    }
                    return true;
                }

                EnqueueUnityAction(ctx, () =>
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    var roots = scene.GetRootGameObjects();

                    var items = new JArray();
                    int count = 0;
                    bool truncated = false;

                    for (int r = 0; r < roots.Length; r++)
                    {
                        var root = roots[r];
                        if (root == null) continue;

                        var all = root.GetComponentsInChildren<Transform>(true);
                        for (int i = 0; i < all.Length; i++)
                        {
                            var tr = all[i];
                            if (tr == null) continue;
                            var go = tr.gameObject;
                            if (go == null) continue;

                            if (isActive.HasValue && go.activeInHierarchy != isActive.Value) continue;
                            if (!string.IsNullOrEmpty(tag))
                            {
                                try { if (!go.CompareTag(tag)) continue; }
                                catch { continue; }
                            }
                            if (layer.HasValue && go.layer != layer.Value) continue;
                            if (!NameMatches(go.name)) continue;

                            var p = includePaths ? GetPath(go) : null;
                            if (!string.IsNullOrEmpty(pathPrefix) && includePaths)
                            {
                                if (p == null || !p.StartsWith(pathPrefix, StringComparison.Ordinal))
                                    continue;
                            }
                            if (!HasRequiredComponents(go)) continue;

                            if (count >= limit) { truncated = true; break; }

                            var item = new JObject
                            {
                                ["instanceId"] = go.GetInstanceID(),
                                ["name"]       = go.name,
                                ["tag"]        = go.tag,
                                ["layer"]      = go.layer,
                                ["activeInHierarchy"] = go.activeInHierarchy
                            };
                            if (includePaths) item["path"] = p ?? "";
                            items.Add(item);
                            count++;
                        }

                        if (truncated) break;
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["count"]     = count,
                        ["items"]     = items,
                        ["truncated"] = truncated
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /create_gameobject ───────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "create_gameobject")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                var name = jbody["name"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(name)) name = "New GameObject";

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Create GameObject";

                var space = jbody["space"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(space)) space = "world";

                var rotationMode = jbody["rotationMode"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(rotationMode)) rotationMode = "euler";

                var primitiveTypeStr = jbody["primitiveType"]?.Value<string>();
                var tag              = jbody["tag"]?.Value<string>();
                var materialPath     = jbody["materialPath"]?.Value<string>();

                int? parentInstanceId  = jbody["parentInstanceId"]?.Value<int?>();
                int? layer             = jbody["layer"]?.Value<int?>();
                bool isActive          = jbody["isActive"]?.Value<bool>() ?? true;
                bool selectAfterCreate = jbody["selectAfterCreate"]?.Value<bool>() ?? false;

                bool hasPos      = TryParseVec3(jbody["position"]   as JObject, out var position);
                bool hasRotEuler = TryParseVec3(jbody["rotation"]   as JObject, out var rotationEuler);
                bool hasScale    = TryParseVec3(jbody["scale"]      as JObject, out var scale);
                bool hasQuat     = TryParseQuat(jbody["quaternion"] as JObject, out var quat);

                EnqueueUnityAction(ctx, () =>
                {
                    GameObject parentGo = null;
                    if (parentInstanceId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(parentInstanceId.Value);
                        parentGo = parentObj as GameObject;
                        if (parentGo == null && parentObj is Component c0) parentGo = c0.gameObject;
                        if (parentGo == null) { Reply(ctx, 404, ErrJson("parentInstanceId not found")); return; }
                    }

                    PrimitiveType? primType = null;
                    if (!string.IsNullOrWhiteSpace(primitiveTypeStr))
                    {
                        if (!Enum.TryParse<PrimitiveType>(primitiveTypeStr, ignoreCase: true, out var pt))
                        {
                            Reply(ctx, 400, ErrJson($"unknown primitiveType '{primitiveTypeStr}'. Valid: Cube, Sphere, Plane, Cylinder, Capsule, Quad"));
                            return;
                        }
                        primType = pt;
                    }

                    if (layer.HasValue && (layer.Value < 0 || layer.Value > 31))
                    {
                        Reply(ctx, 400, ErrJson($"layer must be 0-31, got {layer.Value}"));
                        return;
                    }

                    Material mat = null;
                    if (!string.IsNullOrWhiteSpace(materialPath))
                    {
                        mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                        if (mat == null)
                        {
                            Reply(ctx, 400, ErrJson($"material not found at path '{materialPath}'. Verify the path and that the asset is a Material."));
                            return;
                        }
                    }

                    var go = primType.HasValue
                        ? GameObject.CreatePrimitive(primType.Value)
                        : new GameObject(name);
                    go.name = name;
                    Undo.RegisterCreatedObjectUndo(go, undoLabel);

                    if (parentGo != null)
                        go.transform.SetParent(parentGo.transform, worldPositionStays: true);

                    bool local = string.Equals(space, "local", StringComparison.OrdinalIgnoreCase);
                    if (hasPos) { if (local) go.transform.localPosition = position; else go.transform.position = position; }
                    if (hasScale) go.transform.localScale = scale;

                    if (string.Equals(rotationMode, "quaternion", StringComparison.OrdinalIgnoreCase))
                    {
                        if (hasQuat) { if (local) go.transform.localRotation = quat; else go.transform.rotation = quat; }
                    }
                    else
                    {
                        if (hasRotEuler) { var q2 = Quaternion.Euler(rotationEuler); if (local) go.transform.localRotation = q2; else go.transform.rotation = q2; }
                    }

                    if (!string.IsNullOrWhiteSpace(tag))
                    {
                        try { go.tag = tag; }
                        catch (UnityException ex)
                        {
                            Undo.DestroyObjectImmediate(go);
                            Reply(ctx, 400, ErrJson($"tag '{tag}' does not exist. Add it in Edit > Project Settings > Tags & Layers. ({ex.Message})"));
                            return;
                        }
                    }

                    if (layer.HasValue) go.layer = layer.Value;

                    if (mat != null)
                    {
                        var rend = go.GetComponent<Renderer>();
                        if (rend == null)
                        {
                            Undo.DestroyObjectImmediate(go);
                            Reply(ctx, 400, ErrJson("materialPath was specified but the GameObject has no Renderer. Only primitives (Cube, Sphere, Plane, Cylinder, Capsule, Quad) have a Renderer automatically."));
                            return;
                        }
                        Undo.RecordObject(rend, undoLabel);
                        rend.sharedMaterial = mat;
                    }

                    if (!isActive) go.SetActive(false);
                    if (selectAfterCreate) Selection.activeObject = go;

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"]   = go.GetInstanceID(),
                        ["name"]         = go.name,
                        ["primitiveType"] = primType.HasValue ? (JToken)new JValue(primType.Value.ToString()) : JValue.CreateNull()
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /rename_gameobject ───────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "rename_gameobject")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                var newName = jbody["newName"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(newName)) { Reply(ctx, 400, ErrJson("missing or empty newName")); return; }

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Rename GameObject";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    var oldName = go.name;
                    Undo.RecordObject(go, undoLabel);
                    go.name = newName;

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"] = go.GetInstanceID(),
                        ["oldName"]    = oldName,
                        ["newName"]    = go.name
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /destroy ─────────────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "destroy")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                var mode = jbody["mode"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(mode)) mode = "undoable";

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Destroy";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    if (obj == null) { Reply(ctx, 404, ErrJson("not found")); return; }

                    if (string.Equals(mode, "immediate", StringComparison.OrdinalIgnoreCase))
                        UnityEngine.Object.DestroyImmediate(obj);
                    else
                        Undo.DestroyObjectImmediate(obj);

                    Reply(ctx, 200, new JObject { ["ok"] = true }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /add_component ───────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "add_component")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                var typeName    = jbody["typeName"]?.Value<string>();

                if (!instanceId.HasValue)         { Reply(ctx, 400, ErrJson("missing instanceId")); return; }
                if (string.IsNullOrWhiteSpace(typeName)) { Reply(ctx, 400, ErrJson("missing typeName")); return; }

                var undoLabel    = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Add Component";

                bool allowMultiple = jbody["allowMultiple"]?.Value<bool>() ?? true;

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    var t = ResolveType(typeName);
                    if (t == null) { Reply(ctx, 400, ErrJson($"type not found: {typeName}")); return; }
                    if (!typeof(Component).IsAssignableFrom(t)) { Reply(ctx, 400, ErrJson($"type is not a Component: {typeName}")); return; }

                    if (!allowMultiple)
                    {
                        var existing = go.GetComponent(t);
                        if (existing != null)
                        {
                            Reply(ctx, 409, new JObject
                            {
                                ["error"] = "component already exists",
                                ["componentInstanceId"] = existing.GetInstanceID()
                            }.ToString(Formatting.None));
                            return;
                        }
                    }

                    Undo.RecordObject(go, undoLabel);
                    var comp = Undo.AddComponent(go, t);
                    if (comp == null) { Reply(ctx, 500, ErrJson("failed to add component")); return; }

                    var propsToken = jbody["properties"] as JObject;
                    if (propsToken != null && propsToken.Count > 0)
                    {
                        var (applied, errors) = ApplyPropertiesToComponent(comp, propsToken, undoLabel);
                        Reply(ctx, 200, new JObject
                        {
                            ["componentInstanceId"] = comp.GetInstanceID(),
                            ["typeName"]            = t.Name,
                            ["applied"]             = applied,
                            ["errors"]              = errors
                        }.ToString(Formatting.None));
                    }
                    else
                    {
                        Reply(ctx, 200, new JObject
                        {
                            ["componentInstanceId"] = comp.GetInstanceID(),
                            ["typeName"]            = t.Name
                        }.ToString(Formatting.None));
                    }
                });

                return;
            }

            // ── POST /set_transform ───────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "set_transform")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                var space = jbody["space"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(space)) space = "world";

                var rotationMode = jbody["rotationMode"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(rotationMode)) rotationMode = "euler";

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Set Transform";

                bool hasPos      = TryParseVec3(jbody["position"]   as JObject, out var position);
                bool hasRotEuler = TryParseVec3(jbody["rotation"]   as JObject, out var rotEuler);
                bool hasScale    = TryParseVec3(jbody["scale"]      as JObject, out var scale);
                bool hasQuat     = TryParseQuat(jbody["quaternion"] as JObject, out var quat);
                bool local       = string.Equals(space, "local", StringComparison.OrdinalIgnoreCase);

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    var tr = go.transform;
                    Undo.RecordObject(tr, undoLabel);

                    if (hasPos) { if (local) tr.localPosition = position; else tr.position = position; }
                    if (hasScale) tr.localScale = scale;

                    if (string.Equals(rotationMode, "quaternion", StringComparison.OrdinalIgnoreCase))
                    {
                        if (hasQuat) { if (local) tr.localRotation = quat; else tr.rotation = quat; }
                    }
                    else
                    {
                        if (hasRotEuler) { var q = Quaternion.Euler(rotEuler); if (local) tr.localRotation = q; else tr.rotation = q; }
                    }

                    Reply(ctx, 200, new JObject { ["ok"] = true }.ToString(Formatting.None));
                });

                return;
            }

            // ── GET /get_components ───────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "GET" && path == "get_components")
            {
                var qs = ctx.Request.QueryString;

                int? instanceId = int.TryParse(qs["instanceId"], out var idVal) ? (int?)idVal : null;
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                bool includeTransform = true;
                if (bool.TryParse(qs["includeTransform"], out var itVal)) includeTransform = itVal;

                bool includeDisabled = true;
                if (bool.TryParse(qs["includeDisabled"], out var idisVal)) includeDisabled = idisVal;

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    var compsArray = new JArray();
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        if (comp is Transform && !includeTransform) continue;

                        bool? enabled = null;
                        if (comp is Behaviour b) enabled = b.enabled;
                        else if (comp is Renderer renderer) enabled = renderer.enabled;
                        else if (comp is Collider col) enabled = col.enabled;

                        if (!includeDisabled && enabled.HasValue && !enabled.Value) continue;

                        var entry = new JObject
                        {
                            ["instanceId"] = comp.GetInstanceID(),
                            ["typeName"]   = comp.GetType().FullName
                        };
                        if (enabled.HasValue) entry["enabled"] = enabled.Value;
                        compsArray.Add(entry);
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"]     = go.GetInstanceID(),
                        ["gameObjectName"] = go.name,
                        ["components"]     = compsArray
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /duplicate ───────────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "duplicate")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                int? newParentInstanceId  = jbody["newParentInstanceId"]?.Value<int?>();
                bool selectAfterDuplicate = jbody["selectAfterDuplicate"]?.Value<bool>() ?? false;

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Duplicate";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject original = obj as GameObject;
                    if (original == null && obj is Component c) original = c.gameObject;
                    if (original == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    var duplicate = UnityEngine.Object.Instantiate(original);
                    duplicate.name = original.name;
                    Undo.RegisterCreatedObjectUndo(duplicate, undoLabel);

                    if (newParentInstanceId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(newParentInstanceId.Value);
                        GameObject parentGo = parentObj as GameObject;
                        if (parentGo == null && parentObj is Component pc) parentGo = pc.gameObject;
                        if (parentGo == null)
                        {
                            Undo.DestroyObjectImmediate(duplicate);
                            Reply(ctx, 404, ErrJson("newParentInstanceId not found"));
                            return;
                        }
                        duplicate.transform.SetParent(parentGo.transform, worldPositionStays: true);
                    }
                    else
                    {
                        duplicate.transform.SetParent(original.transform.parent, worldPositionStays: true);
                    }

                    if (selectAfterDuplicate) Selection.activeObject = duplicate;

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"] = duplicate.GetInstanceID(),
                        ["name"]       = duplicate.name
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── GET /hierarchy_tree ───────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "GET" && path == "hierarchy_tree")
            {
                var qs = ctx.Request.QueryString;

                int? rootInstanceId = null;
                if (int.TryParse(qs["rootInstanceId"], out var rootIdVal)) rootInstanceId = rootIdVal;

                bool includeInactive = true;
                if (bool.TryParse(qs["includeInactive"], out var iaVal)) includeInactive = iaVal;

                int maxDepth = 64;
                if (int.TryParse(qs["maxDepth"], out var mdVal)) maxDepth = Mathf.Clamp(mdVal, 1, 256);

                bool includeComponents = false;
                if (bool.TryParse(qs["includeComponents"], out var icVal)) includeComponents = icVal;

                EnqueueUnityAction(ctx, () =>
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

                    JObject BuildNode(Transform tr, int depth)
                    {
                        var go = tr.gameObject;
                        var node = new JObject
                        {
                            ["instanceId"]       = go.GetInstanceID(),
                            ["name"]             = go.name,
                            ["activeSelf"]       = go.activeSelf,
                            ["activeInHierarchy"] = go.activeInHierarchy
                        };

                        if (includeComponents)
                        {
                            var compNames = new JArray();
                            foreach (var comp in go.GetComponents<Component>())
                            {
                                if (comp != null) compNames.Add(comp.GetType().Name);
                            }
                            node["components"] = compNames;
                        }

                        var children = new JArray();
                        if (depth < maxDepth)
                        {
                            for (int i = 0; i < tr.childCount; i++)
                            {
                                var child = tr.GetChild(i);
                                if (!includeInactive && !child.gameObject.activeSelf) continue;
                                children.Add(BuildNode(child, depth + 1));
                            }
                        }
                        node["children"] = children;
                        return node;
                    }

                    if (rootInstanceId.HasValue)
                    {
                        var obj = EditorUtility.InstanceIDToObject(rootInstanceId.Value);
                        GameObject rootGo = obj as GameObject;
                        if (rootGo == null && obj is Component rootComp) rootGo = rootComp.gameObject;
                        if (rootGo == null) { Reply(ctx, 404, ErrJson("rootInstanceId not found")); return; }

                        Reply(ctx, 200, new JObject
                        {
                            ["scene"] = scene.name,
                            ["tree"]  = BuildNode(rootGo.transform, 0)
                        }.ToString(Formatting.None));
                    }
                    else
                    {
                        var roots = scene.GetRootGameObjects();
                        var treeArray = new JArray();
                        foreach (var root in roots)
                        {
                            if (!includeInactive && !root.activeSelf) continue;
                            treeArray.Add(BuildNode(root.transform, 0));
                        }

                        Reply(ctx, 200, new JObject
                        {
                            ["scene"] = scene.name,
                            ["tree"]  = treeArray
                        }.ToString(Formatting.None));
                    }
                });

                return;
            }

            // ── POST /set_component_property ──────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "set_component_property")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                var typeName = jbody["typeName"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(typeName)) { Reply(ctx, 400, ErrJson("missing typeName")); return; }

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Set Property";

                var propertyName    = jbody["property"]?.Value<string>();
                var propertiesToken = jbody["properties"] as JObject;
                bool isMultiMode    = propertiesToken != null && propertiesToken.Count > 0;

                if (!isMultiMode && string.IsNullOrWhiteSpace(propertyName))
                {
                    Reply(ctx, 400, ErrJson("provide either 'property'+'value' for a single property, or 'properties' dict for multiple"));
                    return;
                }

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component objComp) go = objComp.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    Component target = null;
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        var ct = comp.GetType();
                        if (string.Equals(ct.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ct.Name,     typeName, StringComparison.OrdinalIgnoreCase))
                        { target = comp; break; }
                    }
                    if (target == null) { Reply(ctx, 404, ErrJson($"component '{typeName}' not found on GameObject")); return; }

                    if (isMultiMode)
                    {
                        var (applied, errors) = ApplyPropertiesToComponent(target, propertiesToken, undoLabel);
                        Reply(ctx, 200, new JObject
                        {
                            ["typeName"] = target.GetType().Name,
                            ["applied"]  = applied,
                            ["errors"]   = errors
                        }.ToString(Formatting.None));
                    }
                    else
                    {
                        var flags      = BindingFlags.Public | BindingFlags.Instance;
                        var memberType = target.GetType();
                        PropertyInfo prop  = null;
                        FieldInfo    field = null;

                        foreach (var p in memberType.GetProperties(flags))
                        {
                            if (p.CanWrite && string.Equals(p.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                            { prop = p; break; }
                        }
                        if (prop == null)
                        {
                            foreach (var f in memberType.GetFields(flags))
                            {
                                if (string.Equals(f.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                                { field = f; break; }
                            }
                        }
                        if (prop == null && field == null)
                        {
                            Reply(ctx, 400, ErrJson($"writable property or field '{propertyName}' not found on {memberType.Name}"));
                            return;
                        }

                        var valueType = prop != null ? prop.PropertyType : field.FieldType;
                        var value     = ParseJsonValue(jbody["value"], valueType);

                        if (value == null)
                        {
                            Reply(ctx, 400, ErrJson($"could not parse value for type '{valueType.Name}'"));
                            return;
                        }

                        Undo.RecordObject(target, undoLabel);
                        if (prop  != null) prop.SetValue(target, value);
                        else               field.SetValue(target, value);
                        EditorUtility.SetDirty(target);

                        var resolvedName = prop?.Name ?? field.Name;
                        Reply(ctx, 200, new JObject
                        {
                            ["ok"]       = true,
                            ["property"] = resolvedName,
                            ["typeName"] = memberType.Name
                        }.ToString(Formatting.None));
                    }
                });

                return;
            }

            // ── POST /screenshot ──────────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "screenshot")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                var view = jbody["view"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(view)) view = "scene";

                var wRaw = jbody["width"]?.Value<int?>();
                var hRaw = jbody["height"]?.Value<int?>();
                int width  = wRaw.HasValue ? Mathf.Clamp(wRaw.Value, 64, 3840) : 1920;
                int height = hRaw.HasValue ? Mathf.Clamp(hRaw.Value, 64, 2160) : 1080;

                EnqueueUnityAction(ctx, () =>
                {
                    Camera cam = null;
                    if (string.Equals(view, "scene", StringComparison.OrdinalIgnoreCase))
                    {
                        var sv = SceneView.lastActiveSceneView;
                        if (sv != null) cam = sv.camera;
                    }
                    if (cam == null) cam = Camera.main;
                    if (cam == null)
                    {
                        var allCams = UnityEngine.Object.FindObjectsOfType<Camera>();
                        foreach (var c in allCams) { if (c.enabled) { cam = c; break; } }
                    }
                    if (cam == null) { Reply(ctx, 500, ErrJson("no camera found to capture")); return; }

                    var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                    var prevTarget = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = prevTarget;

                    RenderTexture.active = rt;
                    var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    UnityEngine.Object.DestroyImmediate(rt);

                    var screenshotDir = Path.Combine(Application.dataPath, "..", "MCPScreenshots");
                    Directory.CreateDirectory(screenshotDir);
                    var filename = $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                    var fullPath = Path.GetFullPath(Path.Combine(screenshotDir, filename));

                    var bytes = tex.EncodeToPNG();
                    UnityEngine.Object.DestroyImmediate(tex);
                    File.WriteAllBytes(fullPath, bytes);

                    Reply(ctx, 200, new JObject
                    {
                        ["ok"]     = true,
                        ["path"]   = fullPath.Replace("\\", "/"),
                        ["view"]   = view,
                        ["width"]  = width,
                        ["height"] = height
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── GET /component_summary ────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "GET" && path == "component_summary")
            {
                var qs = ctx.Request.QueryString;

                int? instanceId = int.TryParse(qs["instanceId"], out var idVal) ? (int?)idVal : null;
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                var typeName = qs["typeName"];
                if (string.IsNullOrWhiteSpace(typeName)) { Reply(ctx, 400, ErrJson("missing typeName")); return; }

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component objComp) go = objComp.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    Component target = null;
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        var ct = comp.GetType();
                        if (string.Equals(ct.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ct.Name,     typeName, StringComparison.OrdinalIgnoreCase))
                        { target = comp; break; }
                    }
                    if (target == null) { Reply(ctx, 404, ErrJson($"component '{typeName}' not found on GameObject")); return; }

                    var compType   = target.GetType();
                    var flags      = BindingFlags.Public | BindingFlags.Instance;
                    var properties = new JArray();

                    foreach (var prop in compType.GetProperties(flags))
                    {
                        if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;

                        object val;
                        try { val = prop.GetValue(target); }
                        catch { continue; }

                        var serialized = SerializeValue(val, prop.PropertyType);
                        if (serialized == null) continue;

                        properties.Add(new JObject
                        {
                            ["name"]     = prop.Name,
                            ["type"]     = prop.PropertyType.Name,
                            ["writable"] = prop.CanWrite,
                            ["value"]    = serialized
                        });
                    }

                    foreach (var field in compType.GetFields(flags))
                    {
                        object val;
                        try { val = field.GetValue(target); }
                        catch { continue; }

                        var serialized = SerializeValue(val, field.FieldType);
                        if (serialized == null) continue;

                        properties.Add(new JObject
                        {
                            ["name"]     = field.Name,
                            ["type"]     = field.FieldType.Name,
                            ["writable"] = true,
                            ["value"]    = serialized
                        });
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"]     = target.GetInstanceID(),
                        ["gameObjectName"] = go.name,
                        ["typeName"]       = compType.Name,
                        ["fullTypeName"]   = compType.FullName,
                        ["properties"]     = properties
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /find_assets ─────────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "find_assets")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                var typeStr      = jbody["type"]?.Value<string>();
                var nameContains = jbody["nameContains"]?.Value<string>();

                var foldersToken = jbody["folders"] as JArray;
                var folders = new List<string>();
                if (foldersToken != null)
                {
                    foreach (var f in foldersToken)
                    {
                        var s = f?.Value<string>();
                        if (!string.IsNullOrEmpty(s)) folders.Add(s);
                    }
                }
                if (folders.Count == 0) folders.Add("Assets");

                int limit = jbody["limit"]?.Value<int?>() ?? 25;
                limit = Mathf.Clamp(limit, 1, 500);

                bool includeComponents = jbody["includeComponents"]?.Value<bool>() ?? false;
                bool pathsOnly         = jbody["pathsOnly"]?.Value<bool>() ?? false;
                bool includeSize       = jbody["includeSize"]?.Value<bool>() ?? false;
                bool isPrefabType      = string.Equals(typeStr, "Prefab", StringComparison.OrdinalIgnoreCase);

                var filterParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(typeStr)) filterParts.Add($"t:{MapAssetTypeName(typeStr)}");
                if (!string.IsNullOrWhiteSpace(nameContains)) filterParts.Add(nameContains);
                var filter = string.Join(" ", filterParts);

                EnqueueUnityAction(ctx, () =>
                {
                    var guids = AssetDatabase.FindAssets(filter, folders.ToArray());
                    var entries = new List<(string name, string assetPath)>();

                    foreach (var guid in guids)
                    {
                        var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                        if (string.IsNullOrEmpty(assetPath)) continue;

                        if (!string.IsNullOrWhiteSpace(typeStr))
                        {
                            if (isPrefabType)
                            {
                                if (!assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                            }
                            else
                            {
                                var mainType = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
                                if (mainType == null) continue;
                                var expectedName = MapAssetTypeName(typeStr);
                                if (!string.Equals(mainType.Name, expectedName, StringComparison.OrdinalIgnoreCase))
                                    continue;
                            }
                        }

                        var n = Path.GetFileNameWithoutExtension(assetPath);
                        entries.Add((n, assetPath));
                    }

                    entries.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));

                    int total     = entries.Count;
                    int returned  = Math.Min(total, limit);
                    bool truncated = total > limit;

                    var assets = new JArray();
                    for (int i = 0; i < returned; i++)
                    {
                        var (n, assetPath) = entries[i];

                        if (pathsOnly)
                        {
                            assets.Add(assetPath);
                        }
                        else
                        {
                            var entry = new JObject
                            {
                                ["path"] = assetPath,
                                ["name"] = n
                            };

                            if (includeComponents && isPrefabType)
                            {
                                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                                if (prefab != null)
                                {
                                    var compNames = new JArray();
                                    foreach (var comp in prefab.GetComponents<Component>())
                                    {
                                        if (comp == null || comp is Transform) continue;
                                        compNames.Add(comp.GetType().Name);
                                    }
                                    entry["components"] = compNames;
                                }
                            }

                            if (includeSize)
                            {
                                var goAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                                if (goAsset != null)
                                {
                                    var temp = (GameObject)UnityEngine.Object.Instantiate(goAsset);
                                    temp.hideFlags = HideFlags.HideAndDontSave;
                                    temp.transform.position   = Vector3.zero;
                                    temp.transform.rotation   = Quaternion.identity;
                                    temp.transform.localScale = Vector3.one;
                                    try
                                    {
                                        var renderers = temp.GetComponentsInChildren<Renderer>(true);
                                        if (renderers.Length > 0)
                                        {
                                            var b = renderers[0].bounds;
                                            for (int j = 1; j < renderers.Length; j++) b.Encapsulate(renderers[j].bounds);
                                            entry["bounds"] = BoundsToJson(b);
                                        }
                                    }
                                    finally
                                    {
                                        UnityEngine.Object.DestroyImmediate(temp);
                                    }
                                }
                            }

                            assets.Add(entry);
                        }
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["total"]     = total,
                        ["returned"]  = returned,
                        ["truncated"] = truncated,
                        ["assets"]    = assets
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /set_object_reference ────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "set_object_reference")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                var typeName = jbody["typeName"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(typeName)) { Reply(ctx, 400, ErrJson("missing typeName")); return; }

                var fieldName = jbody["field"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(fieldName)) { Reply(ctx, 400, ErrJson("missing field")); return; }

                int?   targetInstanceId = jbody["targetInstanceId"]?.Value<int?>();
                string targetAssetPath  = jbody["targetAssetPath"]?.Value<string>();
                string targetName       = jbody["targetName"]?.Value<string>();

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Set Object Reference";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component objComp) go = objComp.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    Component owner = null;
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        var ct = comp.GetType();
                        if (string.Equals(ct.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ct.Name,     typeName, StringComparison.OrdinalIgnoreCase))
                        { owner = comp; break; }
                    }
                    if (owner == null) { Reply(ctx, 404, ErrJson($"component '{typeName}' not found on GameObject")); return; }

                    var flags    = BindingFlags.Public | BindingFlags.Instance;
                    var compType = owner.GetType();
                    PropertyInfo prop  = null;
                    FieldInfo    field = null;

                    foreach (var p in compType.GetProperties(flags))
                    {
                        if (p.CanWrite && string.Equals(p.Name, fieldName, StringComparison.OrdinalIgnoreCase) &&
                            typeof(UnityEngine.Object).IsAssignableFrom(p.PropertyType))
                        { prop = p; break; }
                    }
                    if (prop == null)
                    {
                        foreach (var f in compType.GetFields(flags))
                        {
                            if (string.Equals(f.Name, fieldName, StringComparison.OrdinalIgnoreCase) &&
                                typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType))
                            { field = f; break; }
                        }
                    }
                    if (prop == null && field == null)
                    {
                        Reply(ctx, 400, ErrJson($"no writable UnityEngine.Object field or property '{fieldName}' found on {compType.Name}"));
                        return;
                    }

                    var fieldType = prop != null ? prop.PropertyType : field.FieldType;

                    UnityEngine.Object target = null;
                    if (targetInstanceId.HasValue)
                    {
                        target = EditorUtility.InstanceIDToObject(targetInstanceId.Value);
                        if (target == null) { Reply(ctx, 404, ErrJson($"targetInstanceId {targetInstanceId.Value} not found")); return; }
                    }
                    else if (!string.IsNullOrWhiteSpace(targetAssetPath))
                    {
                        target = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(targetAssetPath);
                        if (target == null) { Reply(ctx, 404, ErrJson($"asset not found at path '{targetAssetPath}'")); return; }
                    }
                    else if (!string.IsNullOrWhiteSpace(targetName))
                    {
                        var found = GameObject.Find(targetName);
                        if (found == null) { Reply(ctx, 404, ErrJson($"no active GameObject named '{targetName}' found in scene")); return; }
                        target = found;
                    }

                    if (target != null && !fieldType.IsAssignableFrom(target.GetType()))
                    {
                        var coerced = CoerceToFieldType(target, fieldType);
                        if (coerced == null)
                        {
                            Reply(ctx, 400, ErrJson($"type mismatch: field '{fieldName}' expects '{fieldType.Name}' but target is '{target.GetType().Name}' with no compatible coercion"));
                            return;
                        }
                        target = coerced;
                    }

                    Undo.RecordObject(owner, undoLabel);
                    if (prop  != null) prop.SetValue(owner, target);
                    else               field.SetValue(owner, target);
                    EditorUtility.SetDirty(owner);

                    var assignedName = target != null ? target.name : "null";
                    var resolvedName = prop?.Name ?? field.Name;
                    Reply(ctx, 200, new JObject
                    {
                        ["ok"]         = true,
                        ["field"]      = resolvedName,
                        ["assignedTo"] = assignedName
                    }.ToString(Formatting.None));
                });

                return;
            }
            // ── POST /create_material_asset ───────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "create_material_asset")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                var assetPath = jbody["path"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(assetPath)) { Reply(ctx, 400, ErrJson("missing path")); return; }
                if (!assetPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) { Reply(ctx, 400, ErrJson("path must end with .mat")); return; }
                if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal)) { Reply(ctx, 400, ErrJson("path must start with 'Assets/'")); return; }

                var shaderName = jbody["shaderName"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(shaderName)) shaderName = "Universal Render Pipeline/Lit";

                bool overwriteExisting = jbody["overwriteExisting"]?.Value<bool>() ?? false;
                var colorToken = jbody["color"] as JObject;
                var propsToken = jbody["properties"] as JObject;

                EnqueueUnityAction(ctx, () =>
                {
                    var shader = Shader.Find(shaderName);
                    if (shader == null)
                    {
                        Reply(ctx, 400, ErrJson($"shader not found: '{shaderName}'. Common URP shaders: 'Universal Render Pipeline/Lit', 'Universal Render Pipeline/Unlit', 'Universal Render Pipeline/Simple Lit'"));
                        return;
                    }

                    bool exists = AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null;
                    if (exists && !overwriteExisting)
                    {
                        Reply(ctx, 409, ErrJson($"material already exists at '{assetPath}'. Set overwriteExisting=true to replace it."));
                        return;
                    }

                    // Ensure all parent folders exist
                    var dirPath = System.IO.Path.GetDirectoryName(assetPath).Replace("\\", "/");
                    if (!AssetDatabase.IsValidFolder(dirPath))
                    {
                        var parts = dirPath.Split('/');
                        var current = parts[0];
                        for (int i = 1; i < parts.Length; i++)
                        {
                            var next = current + "/" + parts[i];
                            if (!AssetDatabase.IsValidFolder(next))
                                AssetDatabase.CreateFolder(current, parts[i]);
                            current = next;
                        }
                    }

                    // Load existing or create new
                    Material mat;
                    if (exists)
                    {
                        mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        if (mat.shader != shader) mat.shader = shader;
                    }
                    else
                    {
                        mat = new Material(shader);
                    }

                    // Base color shortcut — tries _BaseColor (URP) then _Color (Standard/Legacy)
                    if (colorToken != null)
                    {
                        var c = new Color(
                            colorToken["r"]?.Value<float>() ?? 1f,
                            colorToken["g"]?.Value<float>() ?? 1f,
                            colorToken["b"]?.Value<float>() ?? 1f,
                            colorToken["a"]?.Value<float>() ?? 1f);
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                        else if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                    }

                    // Additional shader properties
                    if (propsToken != null)
                    {
                        foreach (var prop in propsToken.Properties())
                        {
                            if (!mat.HasProperty(prop.Name)) continue;
                            var val = prop.Value;
                            if (val is JObject colorObj)
                            {
                                var c = new Color(
                                    colorObj["r"]?.Value<float>() ?? 0f,
                                    colorObj["g"]?.Value<float>() ?? 0f,
                                    colorObj["b"]?.Value<float>() ?? 0f,
                                    colorObj["a"]?.Value<float>() ?? 1f);
                                mat.SetColor(prop.Name, c);
                            }
                            else if (val.Type == JTokenType.Float || val.Type == JTokenType.Integer)
                            {
                                mat.SetFloat(prop.Name, val.Value<float>());
                            }
                            else if (val.Type == JTokenType.String)
                            {
                                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(val.Value<string>());
                                if (tex != null) mat.SetTexture(prop.Name, tex);
                            }
                        }
                    }

                    if (exists)
                    {
                        EditorUtility.SetDirty(mat);
                        AssetDatabase.SaveAssets();
                    }
                    else
                    {
                        AssetDatabase.CreateAsset(mat, assetPath);
                        AssetDatabase.SaveAssets();
                    }
                    AssetDatabase.Refresh();

                    Reply(ctx, 200, new JObject
                    {
                        ["ok"]         = true,
                        ["path"]       = assetPath,
                        ["shaderName"] = shader.name
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /instantiate_prefab ──────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "instantiate_prefab")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                var assetPath = jbody["assetPath"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(assetPath)) { Reply(ctx, 400, ErrJson("missing assetPath")); return; }

                int? parentInstanceId   = jbody["parentInstanceId"]?.Value<int?>();
                bool worldPositionStays = jbody["worldPositionStays"]?.Value<bool>() ?? true;
                bool selectAfterCreate  = jbody["selectAfterCreate"]?.Value<bool>() ?? false;

                var space = jbody["space"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(space)) space = "world";

                var rotationMode = jbody["rotationMode"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(rotationMode)) rotationMode = "euler";

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Instantiate Prefab";

                bool hasPos      = TryParseVec3(jbody["position"]   as JObject, out var position);
                bool hasRotEuler = TryParseVec3(jbody["rotation"]   as JObject, out var rotationEuler);
                bool hasScale    = TryParseVec3(jbody["scale"]      as JObject, out var scale);
                bool hasQuat     = TryParseQuat(jbody["quaternion"] as JObject, out var quat);

                EnqueueUnityAction(ctx, () =>
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                    if (prefab == null)
                    {
                        Reply(ctx, 404, ErrJson($"prefab not found at '{assetPath}'. Verify the path ends with '.prefab' and exists in the project."));
                        return;
                    }

                    GameObject parentGo = null;
                    if (parentInstanceId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(parentInstanceId.Value);
                        parentGo = parentObj as GameObject;
                        if (parentGo == null && parentObj is Component pc) parentGo = pc.gameObject;
                        if (parentGo == null) { Reply(ctx, 404, ErrJson("parentInstanceId not found")); return; }
                    }

                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parentGo != null ? parentGo.transform : null);
                    if (go == null) { Reply(ctx, 500, ErrJson("PrefabUtility.InstantiatePrefab returned null")); return; }

                    Undo.RegisterCreatedObjectUndo(go, undoLabel);

                    bool local = string.Equals(space, "local", StringComparison.OrdinalIgnoreCase);
                    if (hasPos) { if (local) go.transform.localPosition = position; else go.transform.position = position; }
                    if (hasScale) go.transform.localScale = scale;

                    if (string.Equals(rotationMode, "quaternion", StringComparison.OrdinalIgnoreCase))
                    {
                        if (hasQuat) { if (local) go.transform.localRotation = quat; else go.transform.rotation = quat; }
                    }
                    else
                    {
                        if (hasRotEuler) { var q = Quaternion.Euler(rotationEuler); if (local) go.transform.localRotation = q; else go.transform.rotation = q; }
                    }

                    if (selectAfterCreate) Selection.activeObject = go;

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"] = go.GetInstanceID(),
                        ["name"]       = go.name,
                        ["assetPath"]  = assetPath
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /reparent ────────────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "reparent")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? instanceId = jbody["instanceId"]?.Value<int?>();
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                int? newParentInstanceId = jbody["newParentInstanceId"]?.Value<int?>();
                bool worldPositionStays  = jbody["worldPositionStays"]?.Value<bool>() ?? true;

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Reparent";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    Transform newParent = null;
                    if (newParentInstanceId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(newParentInstanceId.Value);
                        GameObject parentGo = parentObj as GameObject;
                        if (parentGo == null && parentObj is Component pc) parentGo = pc.gameObject;
                        if (parentGo == null) { Reply(ctx, 404, ErrJson("newParentInstanceId not found")); return; }
                        newParent = parentGo.transform;
                    }

                    Undo.SetTransformParent(go.transform, newParent, worldPositionStays, undoLabel);

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"] = go.GetInstanceID(),
                        ["name"]       = go.name,
                        ["newParent"]  = newParent != null ? (JToken)new JValue(newParent.name) : JValue.CreateNull()
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── GET /transform_and_bounds ─────────────────────────────────────────
            if (ctx.Request.HttpMethod == "GET" && path == "transform_and_bounds")
            {
                var qs = ctx.Request.QueryString;
                int? instanceId = int.TryParse(qs["instanceId"], out var idVal) ? (int?)idVal : null;
                if (!instanceId.HasValue) { Reply(ctx, 400, ErrJson("missing instanceId")); return; }

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;
                    if (go == null) { Reply(ctx, 404, ErrJson("GameObject not found")); return; }

                    var tr = go.transform;
                    var transformNode = new JObject
                    {
                        ["position"] = new JObject { ["x"] = tr.position.x,    ["y"] = tr.position.y,    ["z"] = tr.position.z    },
                        ["rotation"] = new JObject { ["x"] = tr.eulerAngles.x, ["y"] = tr.eulerAngles.y, ["z"] = tr.eulerAngles.z },
                        ["scale"]    = new JObject { ["x"] = tr.lossyScale.x,  ["y"] = tr.lossyScale.y,  ["z"] = tr.lossyScale.z  }
                    };

                    JToken boundsNode = JValue.CreateNull();

                    var renderers = go.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length > 0)
                    {
                        var b = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                        boundsNode = BoundsToJson(b);
                    }
                    else
                    {
                        var colliders = go.GetComponentsInChildren<Collider>(true);
                        if (colliders.Length > 0)
                        {
                            var b = colliders[0].bounds;
                            for (int i = 1; i < colliders.Length; i++) b.Encapsulate(colliders[i].bounds);
                            boundsNode = BoundsToJson(b);
                        }
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["instanceId"] = go.GetInstanceID(),
                        ["name"]       = go.name,
                        ["transform"]  = transformNode,
                        ["bounds"]     = boundsNode
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /batch_instantiate ───────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "batch_instantiate")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                var instancesToken = jbody["instances"] as JArray;
                if (instancesToken == null || instancesToken.Count == 0)
                { Reply(ctx, 400, ErrJson("missing or empty 'instances' array")); return; }

                int? globalParentId = jbody["parentInstanceId"]?.Value<int?>();

                var undoLabel = jbody["undoLabel"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Batch Instantiate";

                EnqueueUnityAction(ctx, () =>
                {
                    // Resolve global parent once
                    GameObject globalParentGo = null;
                    if (globalParentId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(globalParentId.Value);
                        globalParentGo = parentObj as GameObject;
                        if (globalParentGo == null && parentObj is Component gpc) globalParentGo = gpc.gameObject;
                        if (globalParentGo == null) { Reply(ctx, 404, ErrJson("parentInstanceId not found")); return; }
                    }

                    Undo.SetCurrentGroupName(undoLabel);
                    int undoGroup = Undo.GetCurrentGroup();

                    int succeeded = 0, failed = 0;
                    var results = new JArray();
                    var errors  = new JArray();

                    for (int i = 0; i < instancesToken.Count; i++)
                    {
                        var item = instancesToken[i] as JObject;
                        if (item == null)
                        { errors.Add(new JObject { ["index"] = i, ["error"] = "invalid entry" }); failed++; continue; }

                        var assetPath = item["assetPath"]?.Value<string>();
                        if (string.IsNullOrWhiteSpace(assetPath))
                        { errors.Add(new JObject { ["index"] = i, ["error"] = "missing assetPath" }); failed++; continue; }

                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                        if (prefab == null)
                        { errors.Add(new JObject { ["index"] = i, ["error"] = $"prefab not found at '{assetPath}'" }); failed++; continue; }

                        // Per-instance parent overrides global
                        GameObject parentGo = globalParentGo;
                        int? perParentId = item["parentInstanceId"]?.Value<int?>();
                        if (perParentId.HasValue)
                        {
                            var pObj = EditorUtility.InstanceIDToObject(perParentId.Value);
                            parentGo = pObj as GameObject;
                            if (parentGo == null && pObj is Component ipc) parentGo = ipc.gameObject;
                            if (parentGo == null)
                            { errors.Add(new JObject { ["index"] = i, ["error"] = $"parentInstanceId {perParentId.Value} not found" }); failed++; continue; }
                        }

                        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parentGo != null ? parentGo.transform : null);
                        if (go == null)
                        { errors.Add(new JObject { ["index"] = i, ["error"] = "InstantiatePrefab returned null" }); failed++; continue; }

                        Undo.RegisterCreatedObjectUndo(go, undoLabel);

                        bool hasPos = TryParseVec3(item["position"] as JObject, out var pos);
                        bool hasRot = TryParseVec3(item["rotation"] as JObject, out var rot);
                        bool hasSca = TryParseVec3(item["scale"]    as JObject, out var sca);

                        if (hasPos) go.transform.position   = pos;
                        if (hasRot) go.transform.rotation   = Quaternion.Euler(rot);
                        if (hasSca) go.transform.localScale = sca;

                        // Bounds — renderers first, fall back to colliders
                        JToken boundsNode = JValue.CreateNull();
                        var renderers = go.GetComponentsInChildren<Renderer>(true);
                        if (renderers.Length > 0)
                        {
                            var b = renderers[0].bounds;
                            for (int j = 1; j < renderers.Length; j++) b.Encapsulate(renderers[j].bounds);
                            boundsNode = BoundsToJson(b);
                        }
                        else
                        {
                            var colliders = go.GetComponentsInChildren<Collider>(true);
                            if (colliders.Length > 0)
                            {
                                var b = colliders[0].bounds;
                                for (int j = 1; j < colliders.Length; j++) b.Encapsulate(colliders[j].bounds);
                                boundsNode = BoundsToJson(b);
                            }
                        }

                        results.Add(new JObject
                        {
                            ["index"]      = i,
                            ["instanceId"] = go.GetInstanceID(),
                            ["name"]       = go.name,
                            ["bounds"]     = boundsNode
                        });
                        succeeded++;
                    }

                    Undo.CollapseUndoOperations(undoGroup);

                    Reply(ctx, 200, new JObject
                    {
                        ["succeeded"] = succeeded,
                        ["failed"]    = failed,
                        ["instances"] = results,
                        ["errors"]    = errors
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /set_environment ─────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "set_environment")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                EnqueueUnityAction(ctx, () =>
                {
                    var applied = new JArray();

                    // Skybox material
                    var skyboxPath = jbody["skyboxPath"]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(skyboxPath))
                    {
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(skyboxPath);
                        if (mat == null) { Reply(ctx, 404, ErrJson($"skybox material not found at '{skyboxPath}'")); return; }
                        RenderSettings.skybox = mat;
                        applied.Add("skybox");
                    }

                    // Ambient mode
                    var ambientModeStr = jbody["ambientMode"]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(ambientModeStr))
                    {
                        if (!Enum.TryParse<UnityEngine.Rendering.AmbientMode>(ambientModeStr, ignoreCase: true, out var ambientMode))
                        { Reply(ctx, 400, ErrJson($"unknown ambientMode '{ambientModeStr}'. Valid: Skybox, Trilight, Flat")); return; }
                        RenderSettings.ambientMode = ambientMode;
                        applied.Add("ambientMode");
                    }

                    // Ambient intensity
                    var ambientIntensity = jbody["ambientIntensity"]?.Value<float?>();
                    if (ambientIntensity.HasValue)
                    {
                        RenderSettings.ambientIntensity = ambientIntensity.Value;
                        applied.Add("ambientIntensity");
                    }

                    // Flat ambient color
                    if (jbody["ambientColor"] is JObject ambColorObj)
                    {
                        RenderSettings.ambientLight = ParseColor(ambColorObj);
                        applied.Add("ambientColor");
                    }

                    // Trilight colors
                    if (jbody["ambientSkyColor"] is JObject skyColorObj)
                    {
                        RenderSettings.ambientSkyColor = ParseColor(skyColorObj);
                        applied.Add("ambientSkyColor");
                    }
                    if (jbody["ambientEquatorColor"] is JObject equColorObj)
                    {
                        RenderSettings.ambientEquatorColor = ParseColor(equColorObj);
                        applied.Add("ambientEquatorColor");
                    }
                    if (jbody["ambientGroundColor"] is JObject gndColorObj)
                    {
                        RenderSettings.ambientGroundColor = ParseColor(gndColorObj);
                        applied.Add("ambientGroundColor");
                    }

                    // Fog
                    var fogEnabled = jbody["fogEnabled"]?.Value<bool?>();
                    if (fogEnabled.HasValue)
                    {
                        RenderSettings.fog = fogEnabled.Value;
                        applied.Add("fogEnabled");
                    }
                    if (jbody["fogColor"] is JObject fogColorObj)
                    {
                        RenderSettings.fogColor = ParseColor(fogColorObj);
                        applied.Add("fogColor");
                    }
                    var fogModeStr = jbody["fogMode"]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(fogModeStr))
                    {
                        if (!Enum.TryParse<FogMode>(fogModeStr, ignoreCase: true, out var fogMode))
                        { Reply(ctx, 400, ErrJson($"unknown fogMode '{fogModeStr}'. Valid: Linear, Exponential, ExponentialSquared")); return; }
                        RenderSettings.fogMode = fogMode;
                        applied.Add("fogMode");
                    }
                    var fogDensity = jbody["fogDensity"]?.Value<float?>();
                    if (fogDensity.HasValue)
                    {
                        RenderSettings.fogDensity = fogDensity.Value;
                        applied.Add("fogDensity");
                    }
                    var fogStart = jbody["fogStartDistance"]?.Value<float?>();
                    if (fogStart.HasValue)
                    {
                        RenderSettings.fogStartDistance = fogStart.Value;
                        applied.Add("fogStartDistance");
                    }
                    var fogEnd = jbody["fogEndDistance"]?.Value<float?>();
                    if (fogEnd.HasValue)
                    {
                        RenderSettings.fogEndDistance = fogEnd.Value;
                        applied.Add("fogEndDistance");
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["ok"]      = true,
                        ["applied"] = applied
                    }.ToString(Formatting.None));
                });

                return;
            }

            // ── POST /validate_path ───────────────────────────────────────────────
            if (ctx.Request.HttpMethod == "POST" && path == "validate_path")
            {
                JObject jbody;
                try { jbody = JObject.Parse(ReadBody(ctx)); }
                catch { Reply(ctx, 400, ErrJson("invalid JSON body")); return; }

                int? groupInstanceId = jbody["groupInstanceId"]?.Value<int?>();
                var instanceIdsToken = jbody["instanceIds"] as JArray;

                float tolerance = jbody["tolerance"]?.Value<float?>() ?? 0.2f;

                var spawnPattern = jbody["spawnNamePattern"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(spawnPattern)) spawnPattern = "spawn";

                var exitPattern = jbody["exitNamePattern"]?.Value<string>();
                if (string.IsNullOrWhiteSpace(exitPattern)) exitPattern = "spawn-end";

                if (!groupInstanceId.HasValue && (instanceIdsToken == null || instanceIdsToken.Count == 0))
                {
                    Reply(ctx, 400, ErrJson("provide either groupInstanceId or a non-empty instanceIds array"));
                    return;
                }

                EnqueueUnityAction(ctx, () =>
                {
                    var gos = new List<GameObject>();

                    if (groupInstanceId.HasValue)
                    {
                        var obj = EditorUtility.InstanceIDToObject(groupInstanceId.Value);
                        GameObject groupGo = obj as GameObject;
                        if (groupGo == null && obj is Component gc) groupGo = gc.gameObject;
                        if (groupGo == null) { Reply(ctx, 404, ErrJson("groupInstanceId not found")); return; }

                        var allTransforms = groupGo.GetComponentsInChildren<Transform>(true);
                        foreach (var t in allTransforms)
                        {
                            if (t == null || t.gameObject == groupGo) continue;
                            gos.Add(t.gameObject);
                        }
                    }
                    else
                    {
                        foreach (var tok in instanceIdsToken)
                        {
                            var obj = EditorUtility.InstanceIDToObject(tok.Value<int>());
                            GameObject go = obj as GameObject;
                            if (go == null && obj is Component c) go = c.gameObject;
                            if (go != null) gos.Add(go);
                        }
                    }

                    if (gos.Count == 0) { Reply(ctx, 400, ErrJson("no valid GameObjects resolved from groupInstanceId/instanceIds")); return; }

                    var tiles = new List<PathTileInfo>();
                    var warnings = new JArray();
                    var failures = new JArray();

                    foreach (var go in gos)
                    {
                        var assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                        if (string.IsNullOrEmpty(assetPath)) continue; // not a prefab instance — not a grid tile, skip entirely
                        string prefabName = Path.GetFileNameWithoutExtension(assetPath);

                        Bounds? bounds = null;
                        var renderers = go.GetComponentsInChildren<Renderer>(true);
                        if (renderers.Length > 0)
                        {
                            var b = renderers[0].bounds;
                            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                            bounds = b;
                        }
                        else
                        {
                            var colliders = go.GetComponentsInChildren<Collider>(true);
                            if (colliders.Length > 0)
                            {
                                var b = colliders[0].bounds;
                                for (int i = 1; i < colliders.Length; i++) b.Encapsulate(colliders[i].bounds);
                                bounds = b;
                            }
                        }
                        if (!bounds.HasValue) continue; // no geometry (e.g. an organizational empty) — not a tile, skip

                        if (!IsUnitScale(go.transform.lossyScale))
                        {
                            var s = go.transform.lossyScale;
                            failures.Add(new JObject
                            {
                                ["tileInstanceId"] = go.GetInstanceID(),
                                ["position"] = new JObject { ["x"] = go.transform.position.x, ["y"] = go.transform.position.y, ["z"] = go.transform.position.z },
                                ["reason"] = $"tile scale ({s.x:F2}, {s.y:F2}, {s.z:F2}) is not 1:1:1 — grid tiles must not be scaled"
                            });
                        }

                        bool parsedOk = TryParseOpenEdges(prefabName, out var localEdges, out var isNoPath);

                        var tile = new PathTileInfo
                        {
                            instanceId = go.GetInstanceID(),
                            prefabName = prefabName,
                            bounds     = bounds.Value,
                            go         = go,
                            isSpawn = prefabName.IndexOf(spawnPattern, StringComparison.OrdinalIgnoreCase) >= 0
                                      && prefabName.IndexOf(exitPattern, StringComparison.OrdinalIgnoreCase) < 0,
                            isExit  = prefabName.IndexOf(exitPattern, StringComparison.OrdinalIgnoreCase) >= 0
                        };

                        // Rotation alignment applies to every tile, regardless of whether it carries
                        // a recognized path suffix — a misrotated prop is still a real placement bug.
                        if (!IsAxisAligned(go.transform.eulerAngles.y))
                        {
                            failures.Add(new JObject
                            {
                                ["tileInstanceId"] = tile.instanceId,
                                ["prefabName"] = prefabName,
                                ["position"] = new JObject { ["x"] = go.transform.position.x, ["y"] = go.transform.position.y, ["z"] = go.transform.position.z },
                                ["reason"]   = $"tile rotation {go.transform.eulerAngles.y:F1} is not aligned to a 90-degree step"
                            });
                            tile.worldOpenEdges = new HashSet<Direction>();
                        }
                        else if (!parsedOk || isNoPath)
                        {
                            // No recognized suffix (not a path tile) or an explicit no-path tile —
                            // neither is a failure, it just has no edges to check.
                            tile.worldOpenEdges = new HashSet<Direction>();
                        }
                        else
                        {
                            tile.worldOpenEdges = RotateEdges(localEdges, go.transform.eulerAngles.y);
                        }

                        // Elevation tiles declare the direction(s) their surface descends toward at rotY 0
                        // via a "ramp<dirs>" token (independent of the trailing path suffix / nopath).
                        if (TryParseRampEdges(prefabName, out var localRamp))
                        {
                            tile.rampEdgesWorld = IsAxisAligned(go.transform.eulerAngles.y)
                                ? RotateEdges(localRamp, go.transform.eulerAngles.y)
                                : new HashSet<Direction>();
                        }

                        tiles.Add(tile);
                    }

                    var adjacency = new Dictionary<int, Dictionary<Direction, int>>();
                    foreach (var tile in tiles) adjacency[tile.instanceId] = new Dictionary<Direction, int>();

                    foreach (var tile in tiles)
                    {
                        foreach (var edge in tile.worldOpenEdges)
                        {
                            var candidates = new List<PathTileInfo>();
                            foreach (var other in tiles)
                            {
                                if (other.instanceId == tile.instanceId) continue;
                                if (IsTouching(tile.bounds, other.bounds, edge, tolerance)) candidates.Add(other);
                            }

                            if (candidates.Count == 0)
                            {
                                failures.Add(new JObject
                                {
                                    ["tileInstanceId"] = tile.instanceId,
                                    ["position"] = new JObject { ["x"] = tile.bounds.center.x, ["y"] = tile.bounds.center.y, ["z"] = tile.bounds.center.z },
                                    ["direction"] = edge.ToString(),
                                    ["reason"]    = "dangling edge - no neighbor tile found in this direction"
                                });
                                continue;
                            }

                            if (candidates.Count > 1)
                            {
                                var ids = new JArray();
                                foreach (var cand in candidates) ids.Add(cand.instanceId);
                                failures.Add(new JObject
                                {
                                    ["tileInstanceId"] = tile.instanceId,
                                    ["direction"]      = edge.ToString(),
                                    ["reason"]          = "ambiguous neighbors - more than one tile touches on this side",
                                    ["candidateInstanceIds"] = ids
                                });
                                continue;
                            }

                            var neighbor = candidates[0];
                            if (!neighbor.worldOpenEdges.Contains(Opposite(edge)))
                            {
                                failures.Add(new JObject
                                {
                                    ["tileInstanceId"]     = tile.instanceId,
                                    ["neighborInstanceId"] = neighbor.instanceId,
                                    ["direction"]          = edge.ToString(),
                                    ["reason"]             = "mismatched connection - neighbor does not have a matching opening"
                                });
                                continue;
                            }

                            adjacency[tile.instanceId][edge] = neighbor.instanceId;
                        }
                    }

                    // ── Elevation checks: tiles whose name carries a "ramp<dirs>" token ──────────
                    // Both checks read heights from the tile's actual mesh, so they test the
                    // name AND the rotation against geometry rather than against each other.
                    const float sampleInset   = 0.05f; // how far inside a tile edge to sample
                    const float seamTolerance = 0.06f; // max visible height step across a seam
                    const float rampDrop      = 0.05f; // a ramp edge must sit at least this far below the tile centre
                    foreach (var tile in tiles)
                    {
                        if (tile.rampEdgesWorld == null) continue;

                        float? centre = SurfaceHeightAt(tile.go, tile.bounds.center.x, tile.bounds.center.z);
                        if (!centre.HasValue)
                        {
                            warnings.Add(new JObject
                            {
                                ["tileInstanceId"] = tile.instanceId,
                                ["prefabName"]     = tile.prefabName,
                                ["reason"]         = "ramp tile has no readable mesh surface - elevation checks skipped"
                            });
                            continue;
                        }

                        // (a) every declared ramp edge must really be a low side of this mesh at its current rotation
                        foreach (var edge in tile.rampEdgesWorld)
                        {
                            var pt = EdgeSample(tile.bounds, edge, 0.5f, sampleInset);
                            float? h = SurfaceHeightAt(tile.go, pt.x, pt.y);
                            if (h.HasValue && h.Value > centre.Value - rampDrop)
                            {
                                failures.Add(new JObject
                                {
                                    ["tileInstanceId"] = tile.instanceId,
                                    ["prefabName"]     = tile.prefabName,
                                    ["position"]       = new JObject { ["x"] = tile.bounds.center.x, ["y"] = tile.bounds.center.y, ["z"] = tile.bounds.center.z },
                                    ["direction"]      = edge.ToString(),
                                    ["reason"]         = $"ramp edge {edge} is not lower than the tile centre (edge {h.Value:F2} vs centre {centre.Value:F2}) - the ramp suffix does not match the mesh at this rotation"
                                });
                            }
                        }

                        // (b) the visible surface must be continuous across every edge that touches another tile
                        foreach (var edge in DirOrder)
                        {
                            var touching = new List<PathTileInfo>();
                            foreach (var other in tiles)
                            {
                                if (other.instanceId == tile.instanceId) continue;
                                if (IsTouching(tile.bounds, other.bounds, edge, tolerance)) touching.Add(other);
                            }
                            if (touching.Count == 0)
                            {
                                warnings.Add(new JObject
                                {
                                    ["tileInstanceId"] = tile.instanceId,
                                    ["prefabName"]     = tile.prefabName,
                                    ["direction"]      = edge.ToString(),
                                    ["reason"]         = "nothing in the checked set touches this edge - seam not checked (include the surrounding ground/top tiles to cover it)"
                                });
                                continue;
                            }

                            float worst = 0f, worstMine = 0f, worstTheirs = 0f; Vector2 worstAt = Vector2.zero; bool sampled = false;
                            foreach (var t in new[] { 0.25f, 0.5f, 0.75f })
                            {
                                var mine   = EdgeSample(tile.bounds, edge, t,  sampleInset);
                                var theirs = EdgeSample(tile.bounds, edge, t, -sampleInset);
                                float? hMine = SurfaceHeightAt(tile.go, mine.x, mine.y);
                                if (!hMine.HasValue) continue;

                                // Stacked tiles (e.g. a raised plateau top) all touch this edge; the visible
                                // surface across the seam is the highest one.
                                float? hTheirs = null;
                                foreach (var other in touching)
                                {
                                    float? ho = SurfaceHeightAt(other.go, theirs.x, theirs.y);
                                    if (ho.HasValue && (!hTheirs.HasValue || ho.Value > hTheirs.Value)) hTheirs = ho;
                                }
                                if (!hTheirs.HasValue) continue;

                                sampled = true;
                                float d = Mathf.Abs(hMine.Value - hTheirs.Value);
                                if (d > worst) { worst = d; worstMine = hMine.Value; worstTheirs = hTheirs.Value; worstAt = mine; }
                            }

                            if (sampled && worst > seamTolerance)
                            {
                                failures.Add(new JObject
                                {
                                    ["tileInstanceId"] = tile.instanceId,
                                    ["prefabName"]     = tile.prefabName,
                                    ["position"]       = new JObject { ["x"] = tile.bounds.center.x, ["y"] = tile.bounds.center.y, ["z"] = tile.bounds.center.z },
                                    ["direction"]      = edge.ToString(),
                                    ["reason"]         = $"height seam mismatch on edge {edge}: this tile is at {worstMine:F2}, neighbour surface is at {worstTheirs:F2} (step {worst:F2}) near ({worstAt.x:F2}, {worstAt.y:F2}) - a ramp or corner is probably rotated wrong"
                                });
                            }
                        }
                    }

                    var spawns = tiles.FindAll(t => t.isSpawn);
                    var exits  = tiles.FindAll(t => t.isExit);
                    var reachableFromAnySpawn = new HashSet<int>();

                    foreach (var spawn in spawns)
                    {
                        var visited = new HashSet<int>();
                        var queue = new Queue<int>();
                        queue.Enqueue(spawn.instanceId);
                        bool foundExit = false;

                        while (queue.Count > 0)
                        {
                            var current = queue.Dequeue();
                            if (!visited.Add(current)) continue;
                            reachableFromAnySpawn.Add(current);
                            if (exits.Exists(e => e.instanceId == current)) foundExit = true;
                            if (adjacency.TryGetValue(current, out var links))
                                foreach (var n in links.Values) queue.Enqueue(n);
                        }

                        if (!foundExit)
                        {
                            failures.Add(new JObject
                            {
                                ["tileInstanceId"] = spawn.instanceId,
                                ["reason"]          = "no continuous path from this spawn to any exit"
                            });
                        }
                    }

                    foreach (var exit in exits)
                    {
                        if (!reachableFromAnySpawn.Contains(exit.instanceId))
                        {
                            failures.Add(new JObject
                            {
                                ["tileInstanceId"] = exit.instanceId,
                                ["reason"]          = "exit is not reachable from any spawn (orphaned)"
                            });
                        }
                    }

                    Reply(ctx, 200, new JObject
                    {
                        ["passed"]   = failures.Count == 0,
                        ["failures"] = failures,
                        ["warnings"] = warnings
                    }.ToString(Formatting.None));
                });

                return;
            }
        }
        catch (Exception e)
        {
            try { Reply(ctx, 500, ErrJson(e.Message)); } catch { }
            Log("Request error: " + e.Message);
            return;
        }

        Reply(ctx, 404, ErrJson("unknown route"));
    }

    // ── Infrastructure ─────────────────────────────────────────────────────────

    static void Reply(HttpListenerContext ctx, int status, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body ?? "");
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.ContentLength64 = bytes.Length;
        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        ctx.Response.OutputStream.Close();
    }

    void EnqueueUnityAction(HttpListenerContext ctx, Action unityAction)
    {
        _mainThread.Enqueue(() =>
        {
            try { unityAction(); }
            catch (Exception e)
            {
                Reply(ctx, 500, ErrJson(e.Message));
                Log("Unity action failed: " + e.Message);
            }
        });
    }

    static string ReadBody(HttpListenerContext ctx)
    {
        using var sr = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8);
        return sr.ReadToEnd();
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    static string ErrJson(string message) =>
        new JObject { ["error"] = message }.ToString(Formatting.None);

    static Color ParseColor(JObject obj) => new Color(
        obj["r"]?.Value<float>() ?? 0f,
        obj["g"]?.Value<float>() ?? 0f,
        obj["b"]?.Value<float>() ?? 0f,
        obj["a"]?.Value<float>() ?? 1f);

    static JObject BoundsToJson(Bounds b) => new JObject
    {
        ["center"] = new JObject { ["x"] = b.center.x, ["y"] = b.center.y, ["z"] = b.center.z },
        ["size"]   = new JObject { ["x"] = b.size.x,   ["y"] = b.size.y,   ["z"] = b.size.z   },
        ["min"]    = new JObject { ["x"] = b.min.x,    ["y"] = b.min.y,    ["z"] = b.min.z    },
        ["max"]    = new JObject { ["x"] = b.max.x,    ["y"] = b.max.y,    ["z"] = b.max.z    }
    };

    static Type ResolveType(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return null;
        var t = Type.GetType(fullName, throwOnError: false);
        if (t != null) return t;
        var asms = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < asms.Length; i++)
        {
            t = asms[i].GetType(fullName, throwOnError: false);
            if (t != null) return t;
        }
        return null;
    }

    static bool TryParseVec3(JObject obj, out Vector3 v)
    {
        v = default;
        if (obj == null) return false;
        var x = obj["x"]?.Value<float?>();
        var y = obj["y"]?.Value<float?>();
        var z = obj["z"]?.Value<float?>();
        if (!x.HasValue || !y.HasValue || !z.HasValue) return false;
        v = new Vector3(x.Value, y.Value, z.Value);
        return true;
    }

    static bool TryParseQuat(JObject obj, out Quaternion q)
    {
        q = default;
        if (obj == null) return false;
        var x = obj["x"]?.Value<float?>();
        var y = obj["y"]?.Value<float?>();
        var z = obj["z"]?.Value<float?>();
        var w = obj["w"]?.Value<float?>();
        if (!x.HasValue || !y.HasValue || !z.HasValue || !w.HasValue) return false;
        q = new Quaternion(x.Value, y.Value, z.Value, w.Value);
        return true;
    }

    static string MapAssetTypeName(string friendlyType)
    {
        switch (friendlyType.ToLowerInvariant())
        {
            case "prefab":           return "Prefab";
            case "scene":            return "SceneAsset";
            case "script":           return "MonoScript";
            case "texture":
            case "texture2d":        return "Texture2D";
            case "physicmaterial":
            case "physicsmaterial":  return "PhysicMaterial";
            case "sprite":           return "Sprite";
            default:                 return friendlyType;
        }
    }

    static UnityEngine.Object CoerceToFieldType(UnityEngine.Object source, Type fieldType)
    {
        if (source == null) return null;
        if (fieldType.IsAssignableFrom(source.GetType())) return source;
        if (source is GameObject goSrc && typeof(Component).IsAssignableFrom(fieldType))
            return goSrc.GetComponent(fieldType);
        if (source is Component compSrc && fieldType == typeof(GameObject))
            return compSrc.gameObject;
        if (source is Component compSrc2 && typeof(Component).IsAssignableFrom(fieldType))
            return compSrc2.gameObject.GetComponent(fieldType);
        return null;
    }

    // Returns a JToken representation of val, or null for unsupported types (caller skips the entry).
    static JToken SerializeValue(object val, Type type)
    {
        if (val == null) return JValue.CreateNull();

        if (type == typeof(float))  return new JValue((float)val);
        if (type == typeof(double)) return new JValue((double)val);
        if (type == typeof(int))    return new JValue((int)val);
        if (type == typeof(long))   return new JValue((long)val);
        if (type == typeof(short))  return new JValue((short)val);
        if (type == typeof(byte))   return new JValue((byte)val);
        if (type == typeof(bool))   return new JValue((bool)val);
        if (type == typeof(string)) return new JValue((string)val);

        if (type == typeof(Color))
        {
            var c = (Color)val;
            return new JObject { ["r"] = c.r, ["g"] = c.g, ["b"] = c.b, ["a"] = c.a };
        }
        if (type == typeof(Vector2))
        {
            var v = (Vector2)val;
            return new JObject { ["x"] = v.x, ["y"] = v.y };
        }
        if (type == typeof(Vector3))
        {
            var v = (Vector3)val;
            return new JObject { ["x"] = v.x, ["y"] = v.y, ["z"] = v.z };
        }
        if (type == typeof(Vector4))
        {
            var v = (Vector4)val;
            return new JObject { ["x"] = v.x, ["y"] = v.y, ["z"] = v.z, ["w"] = v.w };
        }
        if (type == typeof(Quaternion))
        {
            var q = (Quaternion)val;
            return new JObject { ["x"] = q.x, ["y"] = q.y, ["z"] = q.z, ["w"] = q.w };
        }
        if (type.IsEnum)
            return new JValue(val.ToString());

        if (typeof(UnityEngine.Object).IsAssignableFrom(type))
        {
            var uobj = val as UnityEngine.Object;
            if (uobj == null) return JValue.CreateNull();
            return new JObject
            {
                ["instanceId"] = uobj.GetInstanceID(),
                ["name"]       = uobj.name,
                ["type"]       = uobj.GetType().Name
            };
        }

        return null; // unsupported — caller omits this entry
    }

    // Parses a JToken into targetType. Returns null on failure (caller sends 400).
    static object ParseJsonValue(JToken token, Type targetType)
    {
        if (token == null || token.Type == JTokenType.Null) return null;

        try
        {
            if (targetType == typeof(float))  return token.Value<float>();
            if (targetType == typeof(double)) return (double)token.Value<float>();
            if (targetType == typeof(int))    return token.Value<int>();
            if (targetType == typeof(bool))   return token.Value<bool>();
            if (targetType == typeof(string)) return token.Value<string>();

            var obj = token as JObject;

            if (targetType == typeof(Color))
            {
                if (obj == null) return null;
                return new Color(
                    obj["r"]?.Value<float>() ?? 0f,
                    obj["g"]?.Value<float>() ?? 0f,
                    obj["b"]?.Value<float>() ?? 0f,
                    obj["a"]?.Value<float>() ?? 1f);
            }
            if (targetType == typeof(Vector2))
            {
                if (obj == null) return null;
                return new Vector2(obj["x"]?.Value<float>() ?? 0f, obj["y"]?.Value<float>() ?? 0f);
            }
            if (targetType == typeof(Vector3))
            {
                if (obj == null) return null;
                return new Vector3(obj["x"]?.Value<float>() ?? 0f, obj["y"]?.Value<float>() ?? 0f, obj["z"]?.Value<float>() ?? 0f);
            }
            if (targetType == typeof(Vector4))
            {
                if (obj == null) return null;
                return new Vector4(obj["x"]?.Value<float>() ?? 0f, obj["y"]?.Value<float>() ?? 0f, obj["z"]?.Value<float>() ?? 0f, obj["w"]?.Value<float>() ?? 0f);
            }
            if (targetType == typeof(Quaternion))
            {
                if (obj == null) return null;
                return new Quaternion(obj["x"]?.Value<float>() ?? 0f, obj["y"]?.Value<float>() ?? 0f, obj["z"]?.Value<float>() ?? 0f, obj["w"]?.Value<float>() ?? 1f);
            }
            if (targetType.IsEnum)
            {
                if (token.Type == JTokenType.String)
                {
                    try { return Enum.Parse(targetType, token.Value<string>(), ignoreCase: true); } catch { }
                }
                if (token.Type == JTokenType.Integer) return Enum.ToObject(targetType, token.Value<int>());
                return null;
            }
        }
        catch { }

        return null;
    }

    // Applies properties from a JObject dict to a component via reflection.
    static (JArray applied, JArray errors) ApplyPropertiesToComponent(
        Component target, JObject props, string undoLabel)
    {
        var applied = new JArray();
        var errors  = new JArray();
        if (props == null || props.Count == 0) return (applied, errors);

        Undo.RecordObject(target, undoLabel);
        var memberType = target.GetType();
        var flags = BindingFlags.Public | BindingFlags.Instance;

        foreach (var prop in props.Properties())
        {
            var propName  = prop.Name;
            var propValue = prop.Value;

            PropertyInfo pi = null;
            FieldInfo    fi = null;

            foreach (var p in memberType.GetProperties(flags))
            {
                if (p.CanWrite && string.Equals(p.Name, propName, StringComparison.OrdinalIgnoreCase))
                { pi = p; break; }
            }
            if (pi == null)
            {
                foreach (var f in memberType.GetFields(flags))
                {
                    if (string.Equals(f.Name, propName, StringComparison.OrdinalIgnoreCase))
                    { fi = f; break; }
                }
            }

            if (pi == null && fi == null)
            {
                errors.Add(new JObject { ["property"] = propName, ["error"] = $"not found on {memberType.Name}" });
                continue;
            }

            var valueType = pi != null ? pi.PropertyType : fi.FieldType;
            var value     = ParseJsonValue(propValue, valueType);

            if (value == null)
            {
                errors.Add(new JObject { ["property"] = propName, ["error"] = $"could not parse value for type '{valueType.Name}'" });
                continue;
            }

            if (pi != null) pi.SetValue(target, value);
            else            fi.SetValue(target, value);

            applied.Add(pi?.Name ?? fi.Name);
        }

        EditorUtility.SetDirty(target);
        return (applied, errors);
    }

    // ── Path validation helpers ───────────────────────────────────────────────

    enum Direction { N, E, S, W }

    static readonly Direction[] DirOrder = { Direction.N, Direction.E, Direction.S, Direction.W };

    class PathTileInfo
    {
        public int instanceId;
        public string prefabName;
        public Bounds bounds;
        public HashSet<Direction> worldOpenEdges;
        public bool isSpawn;
        public bool isExit;
        public GameObject go;
        // Elevation tiles only: world-space edges the surface descends toward, from a
        // "ramp<N|E|S|W[_..]>" token in the prefab name (e.g. tile-slope-rampN-nopath). Null otherwise.
        public HashSet<Direction> rampEdgesWorld;
    }

    // Extracts open edges from a trailing suffix like "-S_E" or "_S" (letters possibly
    // underscore-joined, hyphen- or underscore-attached to the base name). "_nopath"
    // (any case) is reported via isNoPath instead of matching the letter pattern.
    // Returns false if neither form is found (caller treats the tile as "unknown").
    static bool TryParseOpenEdges(string prefabName, out HashSet<Direction> edges, out bool isNoPath)
    {
        edges = new HashSet<Direction>();
        isNoPath = false;
        if (string.IsNullOrEmpty(prefabName)) return false;

        if (prefabName.EndsWith("nopath", StringComparison.OrdinalIgnoreCase))
        {
            isNoPath = true;
            return true;
        }

        var match = System.Text.RegularExpressions.Regex.Match(prefabName, @"[-_]([NESW](?:_[NESW])*)$");
        if (!match.Success) return false;

        foreach (var letter in match.Groups[1].Value.Split('_'))
        {
            if (Enum.TryParse<Direction>(letter, out var d)) edges.Add(d);
        }
        return edges.Count > 0;
    }

    // Extracts the direction(s) an elevation tile's surface descends toward at rotY 0 from a
    // "ramp<dirs>" token anywhere in the name, e.g. "tile-slope-rampN-nopath" -> {N},
    // "tile-corner-outer-rampN_E-nopath" -> {N,E}, "tile-straight-slope-rampN-N_S" -> {N}.
    // The token is deliberately glued ("rampN", not "ramp-N") so it can never be mistaken for
    // the trailing path-edge suffix. Returns false when the name carries no ramp token.
    static bool TryParseRampEdges(string prefabName, out HashSet<Direction> edges)
    {
        edges = new HashSet<Direction>();
        if (string.IsNullOrEmpty(prefabName)) return false;

        var match = System.Text.RegularExpressions.Regex.Match(prefabName, @"ramp([NESW](?:_[NESW])*)(?=$|[-_])");
        if (!match.Success) return false;

        foreach (var letter in match.Groups[1].Value.Split('_'))
        {
            if (Enum.TryParse<Direction>(letter, out var d)) edges.Add(d);
        }
        return edges.Count > 0;
    }

    // A sample point (x, z) along one edge of a tile: t in 0..1 runs along the edge; inset > 0
    // steps inside the tile, inset < 0 steps just across the seam into the neighbour.
    static Vector2 EdgeSample(Bounds b, Direction edge, float t, float inset)
    {
        switch (edge)
        {
            case Direction.N: return new Vector2(Mathf.Lerp(b.min.x, b.max.x, t), b.max.z - inset);
            case Direction.S: return new Vector2(Mathf.Lerp(b.min.x, b.max.x, t), b.min.z + inset);
            case Direction.E: return new Vector2(b.max.x - inset, Mathf.Lerp(b.min.z, b.max.z, t));
            case Direction.W: return new Vector2(b.min.x + inset, Mathf.Lerp(b.min.z, b.max.z, t));
        }
        return new Vector2(b.center.x, b.center.z);
    }

    // Height of the object's own visible surface at world (x, z): the highest triangle of its
    // meshes that covers the point, walked in world space. No colliders needed. Null if none covers it.
    static float? SurfaceHeightAt(GameObject go, float x, float z)
    {
        float? best = null;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = mf.sharedMesh;
            if (mesh == null) continue;
            var verts = mesh.vertices;
            var tris  = mesh.triangles;
            var m     = mf.transform.localToWorldMatrix;
            var world = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) world[i] = m.MultiplyPoint3x4(verts[i]);
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                if (TriangleHeightAt(world[tris[t]], world[tris[t + 1]], world[tris[t + 2]], x, z, out float y))
                {
                    if (!best.HasValue || y > best.Value) best = y;
                }
            }
        }
        return best;
    }

    // Barycentric test in the XZ plane; vertical/degenerate triangles are skipped.
    static bool TriangleHeightAt(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
    {
        y = 0f;
        float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
        if (Mathf.Abs(d) < 1e-6f) return false;
        float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
        float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
        float l3 = 1f - l1 - l2;
        const float eps = -1e-4f;
        if (l1 < eps || l2 < eps || l3 < eps) return false;
        y = l1 * a.y + l2 * b.y + l3 * c.y;
        return true;
    }

    static HashSet<Direction> RotateEdges(HashSet<Direction> localEdges, float yRotation)
    {
        int steps = Mathf.RoundToInt(yRotation / 90f);
        steps = ((steps % 4) + 4) % 4;

        var rotated = new HashSet<Direction>();
        foreach (var e in localEdges)
        {
            int idx = Array.IndexOf(DirOrder, e);
            rotated.Add(DirOrder[(idx + steps) % 4]);
        }
        return rotated;
    }

    static bool IsAxisAligned(float yRotation, float toleranceDeg = 2f)
    {
        float mod = yRotation % 90f;
        if (mod < 0) mod += 90f;
        return mod <= toleranceDeg || mod >= (90f - toleranceDeg);
    }

    static bool IsUnitScale(Vector3 lossyScale, float tolerance = 0.02f)
    {
        return Mathf.Abs(lossyScale.x - 1f) <= tolerance
            && Mathf.Abs(lossyScale.y - 1f) <= tolerance
            && Mathf.Abs(lossyScale.z - 1f) <= tolerance;
    }

    static Direction Opposite(Direction d)
    {
        switch (d)
        {
            case Direction.N: return Direction.S;
            case Direction.S: return Direction.N;
            case Direction.E: return Direction.W;
            case Direction.W: return Direction.E;
        }
        throw new ArgumentException("unknown direction");
    }

    // Face-to-face touching check — robust to mixed tile footprints, no fixed grid size assumed.
    static bool IsTouching(Bounds a, Bounds b, Direction dir, float tolerance)
    {
        switch (dir)
        {
            case Direction.N: return Mathf.Abs(a.max.z - b.min.z) <= tolerance && RangesOverlap(a.min.x, a.max.x, b.min.x, b.max.x);
            case Direction.S: return Mathf.Abs(a.min.z - b.max.z) <= tolerance && RangesOverlap(a.min.x, a.max.x, b.min.x, b.max.x);
            case Direction.E: return Mathf.Abs(a.max.x - b.min.x) <= tolerance && RangesOverlap(a.min.z, a.max.z, b.min.z, b.max.z);
            case Direction.W: return Mathf.Abs(a.min.x - b.max.x) <= tolerance && RangesOverlap(a.min.z, a.max.z, b.min.z, b.max.z);
        }
        return false;
    }

    static bool RangesOverlap(float aMin, float aMax, float bMin, float bMax) =>
        aMin < bMax - 0.001f && aMax > bMin + 0.001f;
}
