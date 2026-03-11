using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;

public class EditorMcpWindow : EditorWindow
{
    public const int kPort = 8080;

    private UnityMcpBridgeServer _server;

    [MenuItem("MCP/MCP Window")]
    public static void Open()
    {
        GetWindow<EditorMcpWindow>("MCP Window");
    }

    private void OnEnable()
    {
        _server = UnityMcpBridgeServer.GetOrCreate();

        // Pump main-thread actions and refresh UI
        EditorApplication.update += OnEditorUpdate;

        // Stop server when editor quits
        EditorApplication.quitting += OnEditorQuitting;
        AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
    }

    private void OnDisable()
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

    private void OnGUI()
    {
        EditorGUILayout.LabelField("HTTP Server", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.TextField(new GUIContent("URL"), BuildBaseUrl(kPort));
        }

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

            if (GUILayout.Button("Copy URL"))
            {
                var url = _server.IsRunning ? _server.BaseUrl : BuildBaseUrl(kPort);
                EditorGUIUtility.systemCopyBuffer = url;
                _server.Log($"Copied base URL: {url}");
            }
        }
    }

    void TryStartServer()
    {
        var url = BuildBaseUrl(kPort);

        try
        {
            _server.Start(kPort);
            _server.Log($"Started server at {url}");
        }
        catch (Exception e)
        {
            _server.Log($"Failed to start server: {e.Message}");
        }
    }

    static string BuildBaseUrl(int port)
    {
        // HttpListener uses prefixes ending with /
        const string host = "127.0.0.1";

        return $"http://{host}:{port}/";
    }
}
