#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;

public class UnityMcpBridgeWindowOld : EditorWindow
{
    // ---- EditorPrefs keys
    const string K_Port = "UnityMcpBridge.Port";
    const string K_BindLocalhostOnly = "UnityMcpBridge.LocalhostOnly";
    const string K_Token = "UnityMcpBridge.Token";
    const string K_AutoStart = "UnityMcpBridge.AutoStart";

    // ---- UI state
    int _port;
    bool _localhostOnly;
    string _token;
    bool _autoStart;

    Vector2 _logScroll;

    // ---- Server instance
    UnityMcpHttpServerOld _server;

    void OnEnable()
    {
        _port = EditorPrefs.GetInt(K_Port, 7777);
        _localhostOnly = EditorPrefs.GetBool(K_BindLocalhostOnly, true);
        _token = EditorPrefs.GetString(K_Token, GenerateTokenIfMissing());
        _autoStart = EditorPrefs.GetBool(K_AutoStart, false);

        _server = UnityMcpHttpServerOld.GetOrCreate();

        // Auto-start if configured and not running
        if (_autoStart && !_server.IsRunning)
            TryStartServer();

        // Pump main-thread actions and refresh UI
        EditorApplication.update += OnEditorUpdate;

        // Stop server when editor quits
        EditorApplication.quitting += OnEditorQuitting;
        AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
    }

    void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
        EditorApplication.quitting -= OnEditorQuitting;
        AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
    }

    void OnBeforeAssemblyReload()
    {
        // Avoid leaving a dangling listener thread on domain reload
        if (_server != null && _server.IsRunning)
            _server.Stop();
    }

    void OnEditorQuitting()
    {
        if (_server != null && _server.IsRunning)
            _server.Stop();
    }

    void OnEditorUpdate()
    {
        _server?.PumpMainThread();
        Repaint(); // keeps status/logs live
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("HTTP Server", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(_server != null && _server.IsRunning))
        {
            _port = EditorGUILayout.IntField(new GUIContent("Port"), _port);
            _localhostOnly = EditorGUILayout.Toggle(new GUIContent("Bind localhost only"), _localhostOnly);
            _token = EditorGUILayout.TextField(new GUIContent("Auth token"), _token);
        }

        _autoStart = EditorGUILayout.Toggle(new GUIContent("Auto-start on load"), _autoStart);

        EditorGUILayout.Space(6);

        // Save prefs whenever changed
        if (GUI.changed)
        {
            EditorPrefs.SetInt(K_Port, _port);
            EditorPrefs.SetBool(K_BindLocalhostOnly, _localhostOnly);
            EditorPrefs.SetString(K_Token, _token);
            EditorPrefs.SetBool(K_AutoStart, _autoStart);
        }

        DrawStatusBar();

        EditorGUILayout.Space(8);

        using (new GUILayout.HorizontalScope())
        {
            if (!_server.IsRunning)
            {
                if (GUILayout.Button("Start Server", GUILayout.Height(28)))
                    TryStartServer();
            }
            else
            {
                if (GUILayout.Button("Stop Server", GUILayout.Height(28)))
                    _server.Stop();
            }

            if (GUILayout.Button("Copy Base URL"))
            {
                var url = _server.IsRunning ? _server.BaseUrl : BuildBaseUrlPreview(_port, _localhostOnly);
                EditorGUIUtility.systemCopyBuffer = url;
                _server.Log($"Copied base URL: {url}");
            }

            if (GUILayout.Button("Regenerate Token"))
            {
                _token = Guid.NewGuid().ToString("N");
                EditorPrefs.SetString(K_Token, _token);
                if (_server.IsRunning) _server.SetToken(_token);
                _server.Log("Regenerated token.");
            }
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Logs", EditorStyles.boldLabel);

        _logScroll = EditorGUILayout.BeginScrollView(_logScroll);
        foreach (var line in _server.GetRecentLogs(200))
            EditorGUILayout.SelectableLabel(line, GUILayout.Height(16));
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6);

        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Clear Logs"))
                _server.ClearLogs();

            GUILayout.FlexibleSpace();

        }
    }

    void DrawStatusBar()
    {
        var running = _server.IsRunning;
        var status = running ? $"RUNNING  {_server.BaseUrl}" : "STOPPED";
        var mode = EditorApplication.isPlaying ? "Play Mode" : "Edit Mode";

        EditorGUILayout.HelpBox($"{status}\nMode: {mode}", running ? MessageType.Info : MessageType.Warning);
    }

    void TryStartServer()
    {
        if (_port < 1024 || _port > 65535)
        {
            _server.Log("Port must be between 1024 and 65535.");
            return;
        }

        var url = BuildBaseUrlPreview(_port, _localhostOnly);

        try
        {
            _server.SetToken(_token);
            _server.Start(_port, _localhostOnly);
            _server.Log($"Started server at {url}");
        }
        catch (Exception e)
        {
            _server.Log($"Failed to start server: {e.Message}");
        }
    }

    static string GenerateTokenIfMissing()
    {
        var existing = EditorPrefs.GetString(K_Token, "");
        if (!string.IsNullOrEmpty(existing)) return existing;
        var token = Guid.NewGuid().ToString("N");
        EditorPrefs.SetString(K_Token, token);
        return token;
    }

    static string BuildBaseUrlPreview(int port, bool localhostOnly)
    {
        // HttpListener uses prefixes ending with /
        var host = localhostOnly ? "127.0.0.1" : "0.0.0.0";
        // Note: HttpListener doesn't truly bind to 0.0.0.0 the same way on all platforms;
        // safest is localhost-only for now.
        return $"http://{host}:{port}/";
    }
}


// =======================================================
// HTTP Server + main-thread dispatcher + basic router
// =======================================================
internal class UnityMcpHttpServerOld
{
    static UnityMcpHttpServerOld _instance;
    public static UnityMcpHttpServerOld GetOrCreate() => _instance ??= new UnityMcpHttpServerOld();

    readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();
    readonly ConcurrentQueue<string> _logs = new ConcurrentQueue<string>();

    HttpListener _listener;
    Thread _thread;
    volatile bool _running;

    string _baseUrl;
    string _token = "unset";

    public bool IsRunning => _running;
    public string BaseUrl => _baseUrl ?? "http://127.0.0.1:????/";

    UnityMcpHttpServerOld() { }

    public void SetToken(string token) => _token = token ?? "";

    public void Start(int port, bool localhostOnly)
    {
        if (_running) return;

        // Bind to localhost only by default (much safer)
        var host = localhostOnly ? "127.0.0.1" : "+";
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

    public void Log(string message)
    {
        _logs.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}");
        while (_logs.Count > 1000) _logs.TryDequeue(out _);
    }

    public string[] GetRecentLogs(int max)
    {
        // Snapshot
        var arr = _logs.ToArray();
        if (arr.Length <= max) return arr;
        var slice = new string[max];
        Array.Copy(arr, arr.Length - max, slice, 0, max);
        return slice;
    }

    public void ClearLogs()
    {
        while (_logs.TryDequeue(out _)) { }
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

    void SafeHandle(HttpListenerContext ctx)
    {
        try
        {
            if (!Authorize(ctx))
            {
                Reply(ctx, 401, "{\"error\":\"unauthorized\"}");
                return;
            }

            var path = ctx.Request.Url.AbsolutePath.Trim('/');

            if (ctx.Request.HttpMethod == "GET" && path == "state")
            {
                // This endpoint is safe to call Unity APIs (scene info),
                // but do it on main thread and reply AFTER it runs.
                EnqueueUnityAction(ctx, () =>
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    var roots = scene.GetRootGameObjects();
                    var json = $"{{\"scene\":\"{Escape(scene.name)}\",\"rootCount\":{roots.Length},\"isPlaying\":{(EditorApplication.isPlaying ? "true" : "false")}}}";
                    Reply(ctx, 200, json);
                });
                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "create")
            {
                var body = ReadBody(ctx);
                // minimal JSON parse (replace with JsonUtility models if you prefer)
                var name = ExtractString(body, "name") ?? "New GameObject";
                var px = ExtractFloat(body, "x");
                var py = ExtractFloat(body, "y");
                var pz = ExtractFloat(body, "z");
                var hasPos = px.HasValue && py.HasValue && pz.HasValue;

                EnqueueUnityAction(ctx, () =>
                {
                    var go = new GameObject(name);
                    Undo.RegisterCreatedObjectUndo(go, "MCP Create GameObject");
                    if (hasPos) go.transform.position = new Vector3(px.Value, py.Value, pz.Value);

                    var json = $"{{\"instanceId\":{go.GetInstanceID()},\"name\":\"{Escape(go.name)}\"}}";
                    Reply(ctx, 200, json);
                });
                return;
            }

            if (ctx.Request.HttpMethod == "POST" && path == "destroy")
            {
                var body = ReadBody(ctx);
                var id = ExtractInt(body, "instanceId");
                if (!id.HasValue)
                {
                    Reply(ctx, 400, "{\"error\":\"missing instanceId\"}");
                    return;
                }

                EnqueueUnityAction(ctx, () =>
                {
                    var obj = EditorUtility.InstanceIDToObject(id.Value);
                    if (obj == null) { Reply(ctx, 404, "{\"error\":\"not found\"}"); return; }

                    Undo.DestroyObjectImmediate(obj);
                    Reply(ctx, 200, "{\"ok\":true}");
                });
                return;
            }

            Reply(ctx, 404, "{\"error\":\"unknown route\"}");
        }
        catch (Exception e)
        {
            try { Reply(ctx, 500, $"{{\"error\":\"{Escape(e.Message)}\"}}"); } catch { }
            Log("Request error: " + e.Message);
        }
    }

    bool Authorize(HttpListenerContext ctx)
    {
        // Simple shared-secret header
        var got = ctx.Request.Headers["X-MCP-TOKEN"];
        if (string.IsNullOrEmpty(_token)) return false;
        return string.Equals(got, _token, StringComparison.Ordinal);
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

    static void Reply(HttpListenerContext ctx, int status, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body ?? "");
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        ctx.Response.ContentLength64 = bytes.Length;
        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        ctx.Response.OutputStream.Close();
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
}
#endif
