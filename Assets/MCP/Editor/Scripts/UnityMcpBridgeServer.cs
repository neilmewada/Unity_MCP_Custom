using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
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
        // Bind to localhost only by default (much safer)
        var host = "127.0.0.1";
        // "+" tells HttpListener to accept any host for that port, but may require URLACL/admin on Windows.
        // For dev: prefer 127.0.0.1 to avoid permissions trouble.
        var prefix = $"http://{host}:{port}/";
        
        _listener = new HttpListener();
        _listener.Prefixes.Add(prefix);
        _listener.Start();

        _baseUrl = $"http://127.0.0.1:{port}/"; // what clients should use (even if host="+")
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
                // Likely stopping
                if (_running) Log("Listener error (GetContext).");
                break;
            }

            // Handle request per-connection (don’t block listener loop)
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

            if (ctx.Request.HttpMethod == "GET" && path == "gameobjects")
            {
                // Query params
                var qs = ctx.Request.QueryString;

                string nameMatch = qs["nameMatch"] ?? "contains";
                string nameValue = qs["nameValue"]; // optional

                string pathPrefix = qs["pathPrefix"]; // optional
                string tag = qs["tag"];               // optional

                int? layer = null;
                if (int.TryParse(qs["layer"], out var layerVal)) layer = layerVal;

                bool? isActive = null;
                if (bool.TryParse(qs["isActiveInHierarchy"], out var activeVal)) isActive = activeVal;

                int limit = 200;
                if (int.TryParse(qs["limit"], out var limitVal)) limit = Mathf.Clamp(limitVal, 1, 2000);

                bool includePaths = true;
                if (bool.TryParse(qs["includePaths"], out var includePathsVal)) includePaths = includePathsVal;

                string hasComponentsRaw = qs["hasComponents"]; // comma-separated full names
                string[] requiredComponentTypeNames = null;
                if (!string.IsNullOrWhiteSpace(hasComponentsRaw))
                    requiredComponentTypeNames = hasComponentsRaw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

                // Helper: resolve type name -> System.Type (minimal, but works for most UnityEngine / user scripts)
                Type ResolveType(string fullName)
                {
                    if (string.IsNullOrWhiteSpace(fullName)) return null;

                    // Try direct first (works if assembly-qualified or in mscorlib)
                    var t = Type.GetType(fullName, throwOnError: false);
                    if (t != null) return t;

                    // Search loaded assemblies
                    var asms = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < asms.Length; i++)
                    {
                        t = asms[i].GetType(fullName, throwOnError: false);
                        if (t != null) return t;
                    }
                    return null;
                }

                // Helper: compute hierarchy path "/Root/Child"
                string GetPath(GameObject go)
                {
                    if (!includePaths) return null;
                    var sbPath = new StringBuilder();
                    var t = go.transform;
                    while (t != null)
                    {
                        sbPath.Insert(0, "/" + t.name);
                        t = t.parent;
                    }
                    return sbPath.ToString();
                }

                // Helper: name match
                bool NameMatches(string goName)
                {
                    if (string.IsNullOrEmpty(nameValue)) return true;

                    if (nameMatch == "exact")
                        return string.Equals(goName, nameValue, StringComparison.Ordinal);

                    if (nameMatch == "regex")
                    {
                        try { return System.Text.RegularExpressions.Regex.IsMatch(goName, nameValue); }
                        catch { return false; }
                    }

                    // default "contains"
                    return goName != null && goName.IndexOf(nameValue, StringComparison.OrdinalIgnoreCase) >= 0;
                }

                // Helper: component requirement
                bool HasRequiredComponents(GameObject go)
                {
                    if (requiredComponentTypeNames == null || requiredComponentTypeNames.Length == 0)
                        return true;

                    for (int i = 0; i < requiredComponentTypeNames.Length; i++)
                    {
                        var tn = requiredComponentTypeNames[i].Trim();
                        if (string.IsNullOrEmpty(tn)) continue;

                        var type = ResolveType(tn);
                        if (type == null) return false; // can't resolve => treat as missing

                        if (go.GetComponent(type) == null)
                            return false;
                    }
                    return true;
                }

                EnqueueUnityAction(ctx, () =>
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    var roots = scene.GetRootGameObjects();

                    var itemsJson = new StringBuilder();
                    itemsJson.Append("[");
                    int count = 0;
                    bool truncated = false;

                    // Traverse all GOs in active scene
                    for (int r = 0; r < roots.Length; r++)
                    {
                        var root = roots[r];
                        if (root == null) continue;

                        // GetComponentsInChildren(true) returns root too
                        var all = root.GetComponentsInChildren<Transform>(true);
                        for (int i = 0; i < all.Length; i++)
                        {
                            var tr = all[i];
                            if (tr == null) continue;

                            var go = tr.gameObject;
                            if (go == null) continue;

                            // Filters
                            if (isActive.HasValue && go.activeInHierarchy != isActive.Value) continue;
                            if (!string.IsNullOrEmpty(tag))
                            {
                                // CompareTag throws if tag doesn't exist; guard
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

                            // Respect limit
                            if (count >= limit)
                            {
                                truncated = true;
                                break;
                            }

                            if (count > 0) itemsJson.Append(",");

                            itemsJson.Append("{");
                            itemsJson.Append($"\"instanceId\":{go.GetInstanceID()},");
                            itemsJson.Append($"\"name\":\"{Escape(go.name)}\",");
                            if (includePaths)
                                itemsJson.Append($"\"path\":\"{Escape(p ?? "")}\",");
                            itemsJson.Append($"\"tag\":\"{Escape(go.tag)}\",");
                            itemsJson.Append($"\"layer\":{go.layer},");
                            itemsJson.Append($"\"activeInHierarchy\":{(go.activeInHierarchy ? "true" : "false")}");
                            itemsJson.Append("}");

                            count++;
                        }

                        if (truncated) break;
                    }

                    itemsJson.Append("]");

                    var json =
                        "{"
                        + $"\"count\":{count},"
                        + $"\"items\":{itemsJson},"
                        + $"\"truncated\":{(truncated ? "true" : "false")}"
                        + "}";

                    Reply(ctx, 200, json);
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "create_gameobject")
            {
                var body = ReadBody(ctx);

                // name
                var name = ExtractString(body, "name");
                if (string.IsNullOrWhiteSpace(name))
                    name = "New GameObject";

                // optional
                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel))
                    undoLabel = "MCP Create GameObject";

                var space = ExtractString(body, "space");
                if (string.IsNullOrWhiteSpace(space))
                    space = "world"; // default

                var rotationMode = ExtractString(body, "rotationMode");
                if (string.IsNullOrWhiteSpace(rotationMode))
                    rotationMode = "euler";

                // parentInstanceId
                int? parentInstanceId = ExtractInt(body, "parentInstanceId");

                // very minimal bool parse for selectAfterCreate
                // (your tiny JSON helpers don’t parse booleans yet)
                bool selectAfterCreate = body.IndexOf("\"selectAfterCreate\":true", StringComparison.OrdinalIgnoreCase) >= 0;

                // Extract nested vectors by scoping to object substring (simple + works for MVP)
                static string ExtractObject(string json, string key)
                {
                    var marker = $"\"{key}\"";
                    var i = json.IndexOf(marker, StringComparison.Ordinal);
                    if (i < 0) return null;
                    i = json.IndexOf('{', i);
                    if (i < 0) return null;

                    int depth = 0;
                    for (int j = i; j < json.Length; j++)
                    {
                        if (json[j] == '{') depth++;
                        else if (json[j] == '}')
                        {
                            depth--;
                            if (depth == 0)
                                return json.Substring(i, j - i + 1);
                        }
                    }
                    return null;
                }

                static bool TryParseVec3(string objJson, out Vector3 v)
                {
                    v = default;
                    if (string.IsNullOrWhiteSpace(objJson)) return false;

                    var x = ExtractFloat(objJson, "x");
                    var y = ExtractFloat(objJson, "y");
                    var z = ExtractFloat(objJson, "z");
                    if (!x.HasValue || !y.HasValue || !z.HasValue) return false;

                    v = new Vector3(x.Value, y.Value, z.Value);
                    return true;
                }

                static bool TryParseQuat(string objJson, out Quaternion q)
                {
                    q = default;
                    if (string.IsNullOrWhiteSpace(objJson)) return false;

                    var x = ExtractFloat(objJson, "x");
                    var y = ExtractFloat(objJson, "y");
                    var z = ExtractFloat(objJson, "z");
                    var w = ExtractFloat(objJson, "w");
                    if (!x.HasValue || !y.HasValue || !z.HasValue || !w.HasValue) return false;

                    q = new Quaternion(x.Value, y.Value, z.Value, w.Value);
                    return true;
                }

                // nested objects
                var posObj = ExtractObject(body, "position");
                var rotObj = ExtractObject(body, "rotation");
                var quatObj = ExtractObject(body, "quaternion");
                var scaleObj = ExtractObject(body, "scale");

                bool hasPos = TryParseVec3(posObj, out var position);
                bool hasRotEuler = TryParseVec3(rotObj, out var rotationEuler);
                bool hasScale = TryParseVec3(scaleObj, out var scale);
                bool hasQuat = TryParseQuat(quatObj, out var quat);

                EnqueueUnityAction(ctx, () =>
                {
                    // Create GO + Undo
                    var go = new GameObject(name);
                    Undo.RegisterCreatedObjectUndo(go, undoLabel);

                    // Parent if provided
                    if (parentInstanceId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(parentInstanceId.Value);
                        var parentGo = parentObj as GameObject;
                        if (parentGo == null && parentObj is Component comp) parentGo = comp.gameObject;

                        if (parentGo == null)
                        {
                            // Destroy created object (undo will also handle, but be explicit)
                            Undo.DestroyObjectImmediate(go);
                            Reply(ctx, 404, "{\"error\":\"parentInstanceId not found\"}");
                            return;
                        }

                        go.transform.SetParent(parentGo.transform, worldPositionStays: true);
                    }

                    bool local = string.Equals(space, "local", StringComparison.OrdinalIgnoreCase);

                    // Apply transforms (only if provided)
                    if (hasPos)
                    {
                        if (local) go.transform.localPosition = position;
                        else go.transform.position = position;
                    }

                    if (hasScale)
                    {
                        if (local) go.transform.localScale = scale;
                        else
                        {
                            // World scale is not directly settable; MVP choice:
                            // apply to localScale (common expectation) even for "world"
                            go.transform.localScale = scale;
                        }
                    }

                    // Rotation
                    if (string.Equals(rotationMode, "quaternion", StringComparison.OrdinalIgnoreCase))
                    {
                        if (hasQuat)
                        {
                            if (local) go.transform.localRotation = quat;
                            else go.transform.rotation = quat;
                        }
                    }
                    else
                    {
                        // Euler
                        if (hasRotEuler)
                        {
                            var q = Quaternion.Euler(rotationEuler);
                            if (local) go.transform.localRotation = q;
                            else go.transform.rotation = q;
                        }
                    }

                    if (selectAfterCreate)
                        Selection.activeObject = go;

                    // Build minimal response
                    // Path building is optional; keeping minimal (name + id)
                    var json = $"{{\"instanceId\":{go.GetInstanceID()},\"name\":\"{Escape(go.name)}\"}}";
                    Reply(ctx, 200, json);
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "destroy")
            {
                var body = ReadBody(ctx);

                var instanceId = ExtractInt(body, "instanceId");
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                var mode = ExtractString(body, "mode");
                if (string.IsNullOrWhiteSpace(mode))
                    mode = "undoable";

                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel))
                    undoLabel = "MCP Destroy";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    if (obj == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"not found\"}");
                        return;
                    }

                    // Optional: block destroying the active scene root objects while playing, etc.
                    // For now: minimal.

                    if (string.Equals(mode, "immediate", StringComparison.OrdinalIgnoreCase))
                    {
                        UnityEngine.Object.DestroyImmediate(obj);
                    }
                    else
                    {
                        // Undoable
                        // If it's a Component, DestroyObjectImmediate also works and will remove the component.
                        // But in our API, instanceId should usually be the GameObject ID.
                        Undo.DestroyObjectImmediate(obj);
                    }

                    Reply(ctx, 200, "{\"ok\":true}");
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "add_component")
            {
                var body = ReadBody(ctx);

                var instanceId = ExtractInt(body, "instanceId");
                var typeName = ExtractString(body, "typeName");

                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }
                if (string.IsNullOrWhiteSpace(typeName))
                {
                    Reply(ctx, 400, "{\"error\":\"missing typeName\"}");
                    return;
                }

                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel))
                    undoLabel = "MCP Add Component";

                // Minimal bool parse (your tiny helpers don't parse booleans)
                bool allowMultiple = true;
                if (body.IndexOf("\"allowMultiple\":false", StringComparison.OrdinalIgnoreCase) >= 0)
                    allowMultiple = false;

                // Resolve Type by full name across loaded assemblies
                Type ResolveType(string fullName)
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

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);

                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;

                    if (go == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    var t = ResolveType(typeName);
                    if (t == null)
                    {
                        Reply(ctx, 400, $"{{\"error\":\"type not found: {Escape(typeName)}\"}}");
                        return;
                    }

                    if (!typeof(Component).IsAssignableFrom(t))
                    {
                        Reply(ctx, 400, $"{{\"error\":\"type is not a Component: {Escape(typeName)}\"}}");
                        return;
                    }

                    if (!allowMultiple)
                    {
                        var existing = go.GetComponent(t);
                        if (existing != null)
                        {
                            Reply(ctx, 409, $"{{\"error\":\"component already exists\",\"componentInstanceId\":{existing.GetInstanceID()}}}");
                            return;
                        }
                    }

                    Undo.RecordObject(go, undoLabel);
                    var comp = Undo.AddComponent(go, t);
                    if (comp == null)
                    {
                        Reply(ctx, 500, "{\"error\":\"failed to add component\"}");
                        return;
                    }

                    var json = $"{{\"componentInstanceId\":{comp.GetInstanceID()},\"typeName\":\"{Escape(typeName)}\"}}";
                    Reply(ctx, 200, json);
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "set_transform")
            {
                var body = ReadBody(ctx);

                var instanceId = ExtractInt(body, "instanceId");
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                var space = ExtractString(body, "space");
                if (string.IsNullOrWhiteSpace(space))
                    space = "world";

                var rotationMode = ExtractString(body, "rotationMode");
                if (string.IsNullOrWhiteSpace(rotationMode))
                    rotationMode = "euler";

                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel))
                    undoLabel = "MCP Set Transform";

                // Local helper: extract nested object JSON by key ("position", "rotation", "scale", "quaternion")
                static string ExtractObject(string json, string key)
                {
                    var marker = $"\"{key}\"";
                    var i = json.IndexOf(marker, StringComparison.Ordinal);
                    if (i < 0) return null;

                    i = json.IndexOf('{', i);
                    if (i < 0) return null;

                    int depth = 0;
                    for (int j = i; j < json.Length; j++)
                    {
                        if (json[j] == '{') depth++;
                        else if (json[j] == '}')
                        {
                            depth--;
                            if (depth == 0)
                                return json.Substring(i, j - i + 1);
                        }
                    }
                    return null;
                }

                static bool TryParseVec3(string objJson, out Vector3 v)
                {
                    v = default;
                    if (string.IsNullOrWhiteSpace(objJson)) return false;

                    var x = ExtractFloat(objJson, "x");
                    var y = ExtractFloat(objJson, "y");
                    var z = ExtractFloat(objJson, "z");
                    if (!x.HasValue || !y.HasValue || !z.HasValue) return false;

                    v = new Vector3(x.Value, y.Value, z.Value);
                    return true;
                }

                static bool TryParseQuat(string objJson, out Quaternion q)
                {
                    q = default;
                    if (string.IsNullOrWhiteSpace(objJson)) return false;

                    var x = ExtractFloat(objJson, "x");
                    var y = ExtractFloat(objJson, "y");
                    var z = ExtractFloat(objJson, "z");
                    var w = ExtractFloat(objJson, "w");
                    if (!x.HasValue || !y.HasValue || !z.HasValue || !w.HasValue) return false;

                    q = new Quaternion(x.Value, y.Value, z.Value, w.Value);
                    return true;
                }

                var posObj = ExtractObject(body, "position");
                var rotObj = ExtractObject(body, "rotation");
                var scaleObj = ExtractObject(body, "scale");
                var quatObj = ExtractObject(body, "quaternion");

                bool hasPos = TryParseVec3(posObj, out var position);
                bool hasRotEuler = TryParseVec3(rotObj, out var rotEuler);
                bool hasScale = TryParseVec3(scaleObj, out var scale);
                bool hasQuat = TryParseQuat(quatObj, out var quat);

                bool local = string.Equals(space, "local", StringComparison.OrdinalIgnoreCase);

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);

                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;

                    if (go == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    var tr = go.transform;
                    Undo.RecordObject(tr, undoLabel);

                    if (hasPos)
                    {
                        if (local) tr.localPosition = position;
                        else tr.position = position;
                    }

                    if (hasScale)
                    {
                        // Note: "world scale" isn't directly settable; MVP sets localScale.
                        tr.localScale = scale;
                    }

                    if (string.Equals(rotationMode, "quaternion", StringComparison.OrdinalIgnoreCase))
                    {
                        if (hasQuat)
                        {
                            if (local) tr.localRotation = quat;
                            else tr.rotation = quat;
                        }
                    }
                    else
                    {
                        if (hasRotEuler)
                        {
                            var q = Quaternion.Euler(rotEuler);
                            if (local) tr.localRotation = q;
                            else tr.rotation = q;
                        }
                    }

                    Reply(ctx, 200, "{\"ok\":true}");
                });

                return;
            }

            if (ctx.Request.HttpMethod == "GET" && path == "get_components")
            {
                var qs = ctx.Request.QueryString;

                var instanceId = int.TryParse(qs["instanceId"], out var idVal) ? (int?)idVal : null;
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                bool includeTransform = true;
                if (bool.TryParse(qs["includeTransform"], out var itVal)) includeTransform = itVal;

                bool includeDisabled = true;
                if (bool.TryParse(qs["includeDisabled"], out var idisVal)) includeDisabled = idisVal;

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component c) go = c.gameObject;

                    if (go == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    var components = go.GetComponents<Component>();
                    var sb = new StringBuilder();
                    sb.Append("[");
                    int count = 0;

                    foreach (var comp in components)
                    {
                        if (comp == null) continue;
                        if (comp is Transform && !includeTransform) continue;

                        bool? enabled = null;
                        if (comp is Behaviour b) enabled = b.enabled;
                        else if (comp is Renderer renderer) enabled = renderer.enabled;
                        else if (comp is Collider col) enabled = col.enabled;

                        if (!includeDisabled && enabled.HasValue && !enabled.Value) continue;

                        if (count > 0) sb.Append(",");
                        sb.Append("{");
                        sb.Append($"\"instanceId\":{comp.GetInstanceID()},");
                        sb.Append($"\"typeName\":\"{Escape(comp.GetType().FullName)}\"");
                        if (enabled.HasValue)
                            sb.Append($",\"enabled\":{(enabled.Value ? "true" : "false")}");
                        sb.Append("}");
                        count++;
                    }

                    sb.Append("]");

                    var json = "{"
                        + $"\"instanceId\":{go.GetInstanceID()},"
                        + $"\"gameObjectName\":\"{Escape(go.name)}\","
                        + $"\"components\":{sb}"
                        + "}";

                    Reply(ctx, 200, json);
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "duplicate")
            {
                var body = ReadBody(ctx);

                var instanceId = ExtractInt(body, "instanceId");
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                int? newParentInstanceId = ExtractInt(body, "newParentInstanceId");
                bool selectAfterDuplicate = body.IndexOf("\"selectAfterDuplicate\":true", StringComparison.OrdinalIgnoreCase) >= 0;

                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel))
                    undoLabel = "MCP Duplicate";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject original = obj as GameObject;
                    if (original == null && obj is Component c) original = c.gameObject;

                    if (original == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    var duplicate = UnityEngine.Object.Instantiate(original);
                    duplicate.name = original.name; // strip Unity's "(Clone)" suffix
                    Undo.RegisterCreatedObjectUndo(duplicate, undoLabel);

                    // Re-parent: explicit new parent, original's parent, or scene root
                    if (newParentInstanceId.HasValue)
                    {
                        var parentObj = EditorUtility.InstanceIDToObject(newParentInstanceId.Value);
                        GameObject parentGo = parentObj as GameObject;
                        if (parentGo == null && parentObj is Component pc) parentGo = pc.gameObject;

                        if (parentGo == null)
                        {
                            Undo.DestroyObjectImmediate(duplicate);
                            Reply(ctx, 404, "{\"error\":\"newParentInstanceId not found\"}");
                            return;
                        }

                        duplicate.transform.SetParent(parentGo.transform, worldPositionStays: true);
                    }
                    else
                    {
                        // Keep same parent as original
                        duplicate.transform.SetParent(original.transform.parent, worldPositionStays: true);
                    }

                    if (selectAfterDuplicate)
                        Selection.activeObject = duplicate;

                    var json = $"{{\"instanceId\":{duplicate.GetInstanceID()},\"name\":\"{Escape(duplicate.name)}\"}}";
                    Reply(ctx, 200, json);
                });

                return;
            }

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
                    var sb = new StringBuilder();

                    void BuildNode(Transform tr, int depth)
                    {
                        var go = tr.gameObject;
                        sb.Append("{");
                        sb.Append($"\"instanceId\":{go.GetInstanceID()},");
                        sb.Append($"\"name\":\"{Escape(go.name)}\",");
                        sb.Append($"\"activeSelf\":{(go.activeSelf ? "true" : "false")},");
                        sb.Append($"\"activeInHierarchy\":{(go.activeInHierarchy ? "true" : "false")}");

                        if (includeComponents)
                        {
                            var comps = go.GetComponents<Component>();
                            sb.Append(",\"components\":[");
                            int ci = 0;
                            foreach (var comp in comps)
                            {
                                if (comp == null) continue;
                                if (ci > 0) sb.Append(",");
                                sb.Append($"\"{Escape(comp.GetType().Name)}\"");
                                ci++;
                            }
                            sb.Append("]");
                        }

                        sb.Append(",\"children\":[");
                        if (depth < maxDepth)
                        {
                            int childCount = 0;
                            for (int i = 0; i < tr.childCount; i++)
                            {
                                var child = tr.GetChild(i);
                                if (!includeInactive && !child.gameObject.activeSelf) continue;
                                if (childCount > 0) sb.Append(",");
                                BuildNode(child, depth + 1);
                                childCount++;
                            }
                        }
                        sb.Append("]}");
                    }

                    if (rootInstanceId.HasValue)
                    {
                        var obj = EditorUtility.InstanceIDToObject(rootInstanceId.Value);
                        GameObject rootGo = obj as GameObject;
                        if (rootGo == null && obj is Component rootComp) rootGo = rootComp.gameObject;

                        if (rootGo == null)
                        {
                            Reply(ctx, 404, "{\"error\":\"rootInstanceId not found\"}");
                            return;
                        }

                        sb.Append("{");
                        sb.Append($"\"scene\":\"{Escape(scene.name)}\",");
                        sb.Append("\"tree\":");
                        BuildNode(rootGo.transform, 0);
                        sb.Append("}");
                    }
                    else
                    {
                        var roots = scene.GetRootGameObjects();
                        sb.Append("{");
                        sb.Append($"\"scene\":\"{Escape(scene.name)}\",");
                        sb.Append("\"tree\":[");
                        int rootCount = 0;
                        foreach (var root in roots)
                        {
                            if (!includeInactive && !root.activeSelf) continue;
                            if (rootCount > 0) sb.Append(",");
                            BuildNode(root.transform, 0);
                            rootCount++;
                        }
                        sb.Append("]}");
                    }

                    Reply(ctx, 200, sb.ToString());
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "set_component_property")
            {
                var body = ReadBody(ctx);

                var instanceId = ExtractInt(body, "instanceId");
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                var typeName = ExtractString(body, "typeName");
                if (string.IsNullOrWhiteSpace(typeName))
                {
                    Reply(ctx, 400, "{\"error\":\"missing typeName\"}");
                    return;
                }

                var propertyName = ExtractString(body, "property");
                if (string.IsNullOrWhiteSpace(propertyName))
                {
                    Reply(ctx, 400, "{\"error\":\"missing property\"}");
                    return;
                }

                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel))
                    undoLabel = "MCP Set Property";

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component objComp) go = objComp.gameObject;

                    if (go == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    // Find component by full name or short name, case-insensitive
                    Component target = null;
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        var ct = comp.GetType();
                        if (string.Equals(ct.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ct.Name, typeName, StringComparison.OrdinalIgnoreCase))
                        {
                            target = comp;
                            break;
                        }
                    }

                    if (target == null)
                    {
                        Reply(ctx, 404, $"{{\"error\":\"component '{Escape(typeName)}' not found on GameObject\"}}");
                        return;
                    }

                    // Find writable property or public field, case-insensitive
                    var flags = BindingFlags.Public | BindingFlags.Instance;
                    var memberType = target.GetType();
                    PropertyInfo prop = null;
                    FieldInfo field = null;

                    foreach (var p in memberType.GetProperties(flags))
                    {
                        if (p.CanWrite && string.Equals(p.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                        {
                            prop = p;
                            break;
                        }
                    }
                    if (prop == null)
                    {
                        foreach (var f in memberType.GetFields(flags))
                        {
                            if (string.Equals(f.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                            {
                                field = f;
                                break;
                            }
                        }
                    }

                    if (prop == null && field == null)
                    {
                        Reply(ctx, 400, $"{{\"error\":\"writable property or field '{Escape(propertyName)}' not found on {Escape(memberType.Name)}\"}}");
                        return;
                    }

                    var valueType = prop != null ? prop.PropertyType : field.FieldType;
                    var value = ParseJsonValue(body, valueType);

                    if (value == null)
                    {
                        Reply(ctx, 400, $"{{\"error\":\"could not parse value for type '{Escape(valueType.Name)}'\"}}");
                        return;
                    }

                    Undo.RecordObject(target, undoLabel);
                    if (prop != null) prop.SetValue(target, value);
                    else field.SetValue(target, value);
                    EditorUtility.SetDirty(target);

                    var resolvedName = prop?.Name ?? field.Name;
                    Reply(ctx, 200, $"{{\"ok\":true,\"property\":\"{Escape(resolvedName)}\",\"typeName\":\"{Escape(memberType.Name)}\"}}");
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "screenshot")
            {
                var body = ReadBody(ctx);

                var view = ExtractString(body, "view");
                if (string.IsNullOrWhiteSpace(view)) view = "scene";

                int width = 1920;
                int height = 1080;
                var w = ExtractInt(body, "width");
                var h = ExtractInt(body, "height");
                if (w.HasValue) width  = Mathf.Clamp(w.Value, 64, 3840);
                if (h.HasValue) height = Mathf.Clamp(h.Value, 64, 2160);

                EnqueueUnityAction(ctx, () =>
                {
                    // Resolve camera
                    Camera cam = null;
                    if (string.Equals(view, "scene", StringComparison.OrdinalIgnoreCase))
                    {
                        var sv = SceneView.lastActiveSceneView;
                        if (sv != null) cam = sv.camera;
                    }
                    if (cam == null)
                        cam = Camera.main;
                    if (cam == null)
                    {
                        // Last resort: first enabled camera in scene
                        var allCams = UnityEngine.Object.FindObjectsOfType<Camera>();
                        foreach (var c in allCams) { if (c.enabled) { cam = c; break; } }
                    }
                    if (cam == null)
                    {
                        Reply(ctx, 500, "{\"error\":\"no camera found to capture\"}");
                        return;
                    }

                    // Render to texture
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

                    // Save PNG outside Assets/ to avoid Unity importing it
                    var screenshotDir = System.IO.Path.Combine(Application.dataPath, "..", "MCPScreenshots");
                    System.IO.Directory.CreateDirectory(screenshotDir);
                    var filename = $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                    var fullPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(screenshotDir, filename));

                    var bytes = tex.EncodeToPNG();
                    UnityEngine.Object.DestroyImmediate(tex);
                    System.IO.File.WriteAllBytes(fullPath, bytes);

                    var escapedPath = Escape(fullPath.Replace("\\", "/"));
                    Reply(ctx, 200, $"{{\"ok\":true,\"path\":\"{escapedPath}\",\"view\":\"{Escape(view)}\",\"width\":{width},\"height\":{height}}}");
                });

                return;
            }

            if (ctx.Request.HttpMethod == "GET" && path == "component_summary")
            {
                var qs = ctx.Request.QueryString;

                var instanceId = int.TryParse(qs["instanceId"], out var idVal) ? (int?)idVal : null;
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                var typeName = qs["typeName"];
                if (string.IsNullOrWhiteSpace(typeName))
                {
                    Reply(ctx, 400, "{\"error\":\"missing typeName\"}");
                    return;
                }

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component objComp) go = objComp.gameObject;

                    if (go == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    // Find component by full or short name, case-insensitive
                    Component target = null;
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        var ct = comp.GetType();
                        if (string.Equals(ct.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ct.Name,     typeName, StringComparison.OrdinalIgnoreCase))
                        {
                            target = comp;
                            break;
                        }
                    }

                    if (target == null)
                    {
                        Reply(ctx, 404, $"{{\"error\":\"component '{Escape(typeName)}' not found on GameObject\"}}");
                        return;
                    }

                    var compType = target.GetType();
                    var flags    = BindingFlags.Public | BindingFlags.Instance;
                    var sb       = new StringBuilder();
                    sb.Append("[");
                    int count = 0;

                    // Readable properties
                    foreach (var prop in compType.GetProperties(flags))
                    {
                        if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;

                        object val;
                        try { val = prop.GetValue(target); }
                        catch { continue; } // skip props that throw (e.g. Renderer.material clones)

                        var serialized = SerializeValue(val, prop.PropertyType);
                        if (serialized == null) continue; // skip unsupported types

                        if (count > 0) sb.Append(",");
                        sb.Append("{");
                        sb.Append($"\"name\":\"{Escape(prop.Name)}\",");
                        sb.Append($"\"type\":\"{Escape(prop.PropertyType.Name)}\",");
                        sb.Append($"\"writable\":{(prop.CanWrite ? "true" : "false")},");
                        sb.Append($"\"value\":{serialized}");
                        sb.Append("}");
                        count++;
                    }

                    // Public instance fields (common on MonoBehaviours)
                    foreach (var field in compType.GetFields(flags))
                    {
                        object val;
                        try { val = field.GetValue(target); }
                        catch { continue; }

                        var serialized = SerializeValue(val, field.FieldType);
                        if (serialized == null) continue;

                        if (count > 0) sb.Append(",");
                        sb.Append("{");
                        sb.Append($"\"name\":\"{Escape(field.Name)}\",");
                        sb.Append($"\"type\":\"{Escape(field.FieldType.Name)}\",");
                        sb.Append($"\"writable\":true,");
                        sb.Append($"\"value\":{serialized}");
                        sb.Append("}");
                        count++;
                    }

                    sb.Append("]");

                    var json = "{"
                        + $"\"instanceId\":{target.GetInstanceID()},"
                        + $"\"gameObjectName\":\"{Escape(go.name)}\","
                        + $"\"typeName\":\"{Escape(compType.Name)}\","
                        + $"\"fullTypeName\":\"{Escape(compType.FullName)}\","
                        + $"\"properties\":{sb}"
                        + "}";

                    Reply(ctx, 200, json);
                });

                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "set_object_reference")
            {
                var body = ReadBody(ctx);

                var instanceId = ExtractInt(body, "instanceId");
                if (!instanceId.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                var typeName = ExtractString(body, "typeName");
                if (string.IsNullOrWhiteSpace(typeName))
                {
                    Reply(ctx, 400, "{\"error\":\"missing typeName\"}");
                    return;
                }

                var fieldName = ExtractString(body, "field");
                if (string.IsNullOrWhiteSpace(fieldName))
                {
                    Reply(ctx, 400, "{\"error\":\"missing field\"}");
                    return;
                }

                // Resolve the target — exactly one of these should be provided.
                // Omitting all three means intentional null assignment.
                int?   targetInstanceId = ExtractInt(body, "targetInstanceId");
                string targetAssetPath  = ExtractString(body, "targetAssetPath");
                string targetName       = ExtractString(body, "targetName");

                var undoLabel = ExtractString(body, "undoLabel");
                if (string.IsNullOrWhiteSpace(undoLabel)) undoLabel = "MCP Set Object Reference";

                EnqueueUnityAction(ctx, () =>
                {
                    // --- Resolve the component that owns the field ---
                    var obj = EditorUtility.InstanceIDToObject(instanceId.Value);
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component objComp) go = objComp.gameObject;
                    if (go == null)
                    {
                        Reply(ctx, 404, "{\"error\":\"GameObject not found\"}");
                        return;
                    }

                    Component owner = null;
                    foreach (var comp in go.GetComponents<Component>())
                    {
                        if (comp == null) continue;
                        var ct = comp.GetType();
                        if (string.Equals(ct.FullName, typeName, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ct.Name,     typeName, StringComparison.OrdinalIgnoreCase))
                        { owner = comp; break; }
                    }
                    if (owner == null)
                    {
                        Reply(ctx, 404, $"{{\"error\":\"component '{Escape(typeName)}' not found on GameObject\"}}");
                        return;
                    }

                    // --- Reflect: find matching field or property ---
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
                        Reply(ctx, 400, $"{{\"error\":\"no writable UnityEngine.Object field or property '{Escape(fieldName)}' found on {Escape(compType.Name)}\"}}");
                        return;
                    }

                    var fieldType = prop != null ? prop.PropertyType : field.FieldType;

                    // --- Resolve the target object ---
                    UnityEngine.Object target = null;

                    if (targetInstanceId.HasValue)
                    {
                        target = EditorUtility.InstanceIDToObject(targetInstanceId.Value);
                        if (target == null)
                        {
                            Reply(ctx, 404, $"{{\"error\":\"targetInstanceId {targetInstanceId.Value} not found\"}}");
                            return;
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(targetAssetPath))
                    {
                        target = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(targetAssetPath);
                        if (target == null)
                        {
                            Reply(ctx, 404, $"{{\"error\":\"asset not found at path '{Escape(targetAssetPath)}'\"}}");
                            return;
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(targetName))
                    {
                        var found = GameObject.Find(targetName);
                        if (found == null)
                        {
                            Reply(ctx, 404, $"{{\"error\":\"no active GameObject named '{Escape(targetName)}' found in scene\"}}");
                            return;
                        }
                        target = found;
                    }
                    // else: target stays null → intentional null/clear assignment

                    // --- Auto-coerce target type to match field type ---
                    if (target != null && !fieldType.IsAssignableFrom(target.GetType()))
                    {
                        var coerced = CoerceToFieldType(target, fieldType);
                        if (coerced == null)
                        {
                            Reply(ctx, 400,
                                $"{{\"error\":\"type mismatch: field '{Escape(fieldName)}' expects '{Escape(fieldType.Name)}' "
                                + $"but target is '{Escape(target.GetType().Name)}' with no compatible coercion\"}}");
                            return;
                        }
                        target = coerced;
                    }

                    // --- Apply with Undo ---
                    Undo.RecordObject(owner, undoLabel);
                    if (prop  != null) prop.SetValue(owner, target);
                    else               field.SetValue(owner, target);
                    EditorUtility.SetDirty(owner);

                    var assignedName = target != null ? target.name : "null";
                    var resolvedName = prop?.Name ?? field.Name;
                    Reply(ctx, 200,
                        $"{{\"ok\":true,"
                        + $"\"field\":\"{Escape(resolvedName)}\","
                        + $"\"assignedTo\":\"{Escape(assignedName)}\"}}");
                });

                return;
            }
        }
        catch (Exception e)
        {
            try { Reply(ctx, 500, $"{{\"error\":\"{Escape(e.Message)}\"}}"); } catch { }
            Log("Request error: " + e.Message);
            return;
        }

        Reply(ctx, 404, "{\"error\":\"unknown route\"}");
        return;
    }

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
        // Important: ctx.Response must be written exactly once.
        // We enqueue the action so it runs on Unity main thread.
        _mainThread.Enqueue(() =>
        {
            try
            {
                unityAction();
            }
            catch (Exception e)
            {
                Reply(ctx, 500, $"{{\"error\":\"{Escape(e.Message)}\"}}");
                Log("Unity action failed: " + e.Message);
            }
        });
    }

    static string ReadBody(HttpListenerContext ctx)
    {
        using var sr = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8);
        return sr.ReadToEnd();
    }

    // ---- tiny helpers (keep minimal; replace with proper JSON later)
    static int? ExtractInt(string json, string key)
    {
        var s = ExtractStringRaw(json, key);
        if (s == null) return null;
        if (int.TryParse(s, out var v)) return v;
        return null;
    }
    static float? ExtractFloat(string json, string key)
    {
        var s = ExtractStringRaw(json, key);
        if (s == null) return null;
        if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
        return null;
    }
    static string ExtractString(string json, string key)
    {
        // expects "key":"value"
        var marker = $"\"{key}\"";
        var i = json.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return null;
        i = json.IndexOf(':', i);
        if (i < 0) return null;
        i++;
        while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
        if (i >= json.Length || json[i] != '"') return null;
        i++;
        var j = json.IndexOf('"', i);
        if (j < 0) return null;
        return json.Substring(i, j - i);
    }
    static string ExtractStringRaw(string json, string key)
    {
        // expects "key":123 or "key": 1.23
        var marker = $"\"{key}\"";
        var i = json.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return null;
        i = json.IndexOf(':', i);
        if (i < 0) return null;
        i++;
        while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
        var j = i;
        while (j < json.Length && ("-+.0123456789".IndexOf(json[j]) >= 0)) j++;
        if (j == i) return null;
        return json.Substring(i, j - i);
    }
    static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    // Extracts the JSON object under the "value" key e.g. "value": {"r":1,"g":0,...}
    static string ExtractValueObject(string json)
    {
        var marker = "\"value\"";
        var i = json.IndexOf(marker, StringComparison.Ordinal);
        if (i < 0) return null;
        i = json.IndexOf('{', i);
        if (i < 0) return null;
        int depth = 0;
        for (int j = i; j < json.Length; j++)
        {
            if (json[j] == '{') depth++;
            else if (json[j] == '}') { depth--; if (depth == 0) return json.Substring(i, j - i + 1); }
        }
        return null;
    }

    // Coerces a UnityEngine.Object to match the field's expected type.
    // Handles the common cases where Claude passes a GameObject but the field wants a Component, and vice-versa.
    static UnityEngine.Object CoerceToFieldType(UnityEngine.Object source, Type fieldType)
    {
        if (source == null) return null;
        if (fieldType.IsAssignableFrom(source.GetType())) return source; // already compatible

        // GameObject → Component  (most common: field=Camera, target=the camera's GO)
        if (source is GameObject goSrc && typeof(Component).IsAssignableFrom(fieldType))
            return goSrc.GetComponent(fieldType);

        // Component → GameObject  (field=GameObject, target=some component on that GO)
        if (source is Component compSrc && fieldType == typeof(GameObject))
            return compSrc.gameObject;

        // Component → different Component on the same GO  (e.g. field=Rigidbody, target=Transform)
        if (source is Component compSrc2 && typeof(Component).IsAssignableFrom(fieldType))
            return compSrc2.gameObject.GetComponent(fieldType);

        return null; // no coercion possible
    }

    // Serializes a value to a JSON fragment. Returns null for unsupported types (caller skips them).
    // Supports: float, double, int, long, bool, string, Color, Vector2/3/4, Quaternion, Enum, UnityEngine.Object.
    static string SerializeValue(object val, Type type)
    {
        if (val == null) return "null";

        if (type == typeof(float))   return ((float)val).ToString("G6", CultureInfo.InvariantCulture);
        if (type == typeof(double))  return ((double)val).ToString("G6", CultureInfo.InvariantCulture);
        if (type == typeof(int))     return ((int)val).ToString();
        if (type == typeof(long))    return ((long)val).ToString();
        if (type == typeof(short))   return ((short)val).ToString();
        if (type == typeof(byte))    return ((byte)val).ToString();
        if (type == typeof(bool))    return (bool)val ? "true" : "false";
        if (type == typeof(string))  return $"\"{Escape((string)val)}\"";

        if (type == typeof(Color))
        {
            var c = (Color)val;
            return $"{{\"r\":{c.r.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"g\":{c.g.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"b\":{c.b.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"a\":{c.a.ToString("G6", CultureInfo.InvariantCulture)}}}";
        }
        if (type == typeof(Vector2))
        {
            var v = (Vector2)val;
            return $"{{\"x\":{v.x.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"y\":{v.y.ToString("G6", CultureInfo.InvariantCulture)}}}";
        }
        if (type == typeof(Vector3))
        {
            var v = (Vector3)val;
            return $"{{\"x\":{v.x.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"y\":{v.y.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"z\":{v.z.ToString("G6", CultureInfo.InvariantCulture)}}}";
        }
        if (type == typeof(Vector4))
        {
            var v = (Vector4)val;
            return $"{{\"x\":{v.x.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"y\":{v.y.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"z\":{v.z.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"w\":{v.w.ToString("G6", CultureInfo.InvariantCulture)}}}";
        }
        if (type == typeof(Quaternion))
        {
            var q = (Quaternion)val;
            return $"{{\"x\":{q.x.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"y\":{q.y.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"z\":{q.z.ToString("G6", CultureInfo.InvariantCulture)},"
                 + $"\"w\":{q.w.ToString("G6", CultureInfo.InvariantCulture)}}}";
        }
        if (type.IsEnum)
            return $"\"{Escape(val.ToString())}\"";

        if (typeof(UnityEngine.Object).IsAssignableFrom(type))
        {
            var uobj = val as UnityEngine.Object;
            if (uobj == null) return "null";
            return $"{{\"instanceId\":{uobj.GetInstanceID()},"
                 + $"\"name\":\"{Escape(uobj.name)}\","
                 + $"\"type\":\"{Escape(uobj.GetType().Name)}\"}}";
        }

        return null; // unsupported type — caller skips this entry
    }

    // Parses the "value" field from the request body into the given target type.
    // Supports: float, double, int, bool, string, Color, Vector2, Vector3, Vector4, Quaternion, Enum.
    static object ParseJsonValue(string body, Type targetType)
    {
        if (targetType == typeof(float))
        {
            var f = ExtractFloat(body, "value");
            return f.HasValue ? (object)f.Value : null;
        }
        if (targetType == typeof(double))
        {
            var f = ExtractFloat(body, "value");
            return f.HasValue ? (object)(double)f.Value : null;
        }
        if (targetType == typeof(int))
        {
            var i = ExtractInt(body, "value");
            return i.HasValue ? (object)i.Value : null;
        }
        if (targetType == typeof(bool))
        {
            var marker = "\"value\"";
            var idx = body.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) return null;
            idx = body.IndexOf(':', idx) + 1;
            while (idx < body.Length && char.IsWhiteSpace(body[idx])) idx++;
            if (idx + 4 <= body.Length && body.Substring(idx, 4) == "true")  return true;
            if (idx + 5 <= body.Length && body.Substring(idx, 5) == "false") return false;
            return null;
        }
        if (targetType == typeof(string))
            return ExtractString(body, "value");
        if (targetType == typeof(Color))
        {
            var obj = ExtractValueObject(body);
            if (obj == null) return null;
            return new Color(
                ExtractFloat(obj, "r") ?? 0f,
                ExtractFloat(obj, "g") ?? 0f,
                ExtractFloat(obj, "b") ?? 0f,
                ExtractFloat(obj, "a") ?? 1f);
        }
        if (targetType == typeof(Vector2))
        {
            var obj = ExtractValueObject(body);
            if (obj == null) return null;
            return new Vector2(ExtractFloat(obj, "x") ?? 0f, ExtractFloat(obj, "y") ?? 0f);
        }
        if (targetType == typeof(Vector3))
        {
            var obj = ExtractValueObject(body);
            if (obj == null) return null;
            return new Vector3(ExtractFloat(obj, "x") ?? 0f, ExtractFloat(obj, "y") ?? 0f, ExtractFloat(obj, "z") ?? 0f);
        }
        if (targetType == typeof(Vector4))
        {
            var obj = ExtractValueObject(body);
            if (obj == null) return null;
            return new Vector4(ExtractFloat(obj, "x") ?? 0f, ExtractFloat(obj, "y") ?? 0f, ExtractFloat(obj, "z") ?? 0f, ExtractFloat(obj, "w") ?? 0f);
        }
        if (targetType == typeof(Quaternion))
        {
            var obj = ExtractValueObject(body);
            if (obj == null) return null;
            return new Quaternion(ExtractFloat(obj, "x") ?? 0f, ExtractFloat(obj, "y") ?? 0f, ExtractFloat(obj, "z") ?? 0f, ExtractFloat(obj, "w") ?? 1f);
        }
        if (targetType.IsEnum)
        {
            var s = ExtractString(body, "value");
            if (s != null) { try { return Enum.Parse(targetType, s, ignoreCase: true); } catch { } }
            var i = ExtractInt(body, "value");
            if (i.HasValue) return Enum.ToObject(targetType, i.Value);
            return null;
        }
        return null;
    }
}
