using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.AI;

internal static class HHMCourseFrameDebugger
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string SessionKey = "HHM.Coursework.FrameDebugger";
    private static double deadline, enableAt;
    private static EditorWindow gameView, debugger;
    private static Type utility;

    public static void Start()
    {
        ExportProfiler();
        SessionState.SetBool(SessionKey, true);
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        ShowGameView();
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.isPlaying = true;
    }

    private static void ExportProfiler()
    {
        string destination = Environment.GetEnvironmentVariable("HHM_FRAME_DEBUGGER_OUTPUT");
        string directory = Path.GetDirectoryName(destination);
        string rawPath = Path.Combine(directory, "diagnostic", "unity-profiler.raw");
        if (!File.Exists(rawPath) || !ProfilerDriver.LoadProfile(rawPath, false))
        {
            Debug.LogWarning("Unity Profiler could not load the saved Player capture.");
            return;
        }

        int first = ProfilerDriver.firstFrameIndex;
        int last = ProfilerDriver.lastFrameIndex;
        var counts = new Dictionary<string, (int count, double ms)>();
        int sampled = 0;
        for (int i = first; i <= last; i += Math.Max(1, (last - first + 1) / 120))
        {
            using var frame = ProfilerDriver.GetRawFrameDataView(i, 0);
            if (!frame.valid) continue;
            sampled++;
            for (int j = 0; j < frame.sampleCount; j++)
            {
                string marker = frame.GetSampleName(j);
                if (string.IsNullOrEmpty(marker)) continue;
                counts.TryGetValue(marker, out var aggregate);
                counts[marker] = (aggregate.count + 1, aggregate.ms + frame.GetSampleTimeMs(j));
            }
        }

        File.WriteAllText(Path.Combine(directory, "profiler-import.txt"),
            $"loaded=True\nfirst_frame_index={first}\nlast_frame_index={last}\nmain_thread_frames_sampled={sampled}\n");
        using var csv = new StreamWriter(Path.Combine(directory, "profiler-main-markers.csv"));
        csv.WriteLine("marker,calls,inclusive_ms_sum");
        foreach (var marker in counts.OrderByDescending(row => row.Value.ms))
            csv.WriteLine(FormattableString.Invariant($"{Cell(marker.Key)},{marker.Value.count},{marker.Value.ms:F6}"));
    }

    [InitializeOnLoadMethod]
    private static void ResumeAfterReload()
    {
        if (SessionState.GetBool(SessionKey, false))
            EditorApplication.playModeStateChanged += OnPlayMode;
    }

    private static Type EditorType(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType(name, false);
            if (type != null) return type;
        }
        throw new TypeLoadException(name);
    }

    private static void ShowGameView()
    {
        gameView = EditorWindow.GetWindow(EditorType("UnityEditor.GameView"));
        gameView.Show();
        gameView.Focus();
    }

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        SessionState.SetBool(SessionKey, false);
        Application.runInBackground = true;
        ShowGameView();
        enableAt = EditorApplication.timeSinceStartup + 4;
        deadline = enableAt + 18;
        EditorApplication.update += Capture;
    }

    private static void Capture()
    {
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (now > deadline) throw new TimeoutException("Frame Debugger did not provide any rendered events.");
            if (now < enableAt) return;
            if (debugger == null)
            {
                var player = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
                if (player != null)
                {
                    player.playerCanMove = false;
                    player.cameraCanMove = false;
                }
                UnityEngine.Object.FindFirstObjectByType<TorchController>()?.SetTorchEnabled(true);
                var agent = UnityEngine.Object.FindFirstObjectByType<ChuckAI>()?.GetComponent<NavMeshAgent>();
                string destination = Environment.GetEnvironmentVariable("HHM_FRAME_DEBUGGER_OUTPUT");
                using (var state = new StreamWriter(Path.Combine(Path.GetDirectoryName(destination), "scene-diagnostics.txt")))
                {
                    state.WriteLine($"chuck_on_navmesh={agent != null && agent.isOnNavMesh}");
                    foreach (var audio in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                    {
                        if (audio.clip != null && audio.clip.length > 30)
                            state.WriteLine($"audio={audio.clip.name}, load_type={audio.clip.loadType}, playing={audio.isPlaying}");
                    }
                }

                Type window = EditorType("UnityEditor.FrameDebuggerWindow");
                utility = EditorType("UnityEditorInternal.FrameDebuggerInternal.FrameDebuggerUtility");
                debugger = (EditorWindow)window.GetMethod("OpenWindow", Static).Invoke(null, null);
                debugger.Show();
                const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                var enable = window.GetMethod("RequestTogglingFrameDebugger", instance)
                    ?? window.GetMethod("EnableFrameDebugger", instance);
                if (enable == null) throw new MissingMethodException(window.FullName, "EnableFrameDebugger");
                enable.Invoke(debugger, null);
                gameView.Repaint();
                return;
            }

            Array events = (Array)utility.GetMethod("GetFrameEvents", Static).Invoke(null, null);
            if (events == null || events.Length == 0)
            {
                gameView.Repaint();
                debugger.Repaint();
                return;
            }

            string path = Environment.GetEnvironmentVariable("HHM_FRAME_DEBUGGER_OUTPUT");
            var nameMethod = utility.GetMethod("GetFrameEventInfoName", Static);
            var objectMethod = utility.GetMethod("GetFrameEventObject", Static);
            using (var csv = new StreamWriter(path))
            {
                csv.WriteLine("index,type,event,object");
                for (int i = 0; i < events.Length; i++)
                {
                    object frameEvent = events.GetValue(i);
                    object type = frameEvent.GetType().GetField("m_Type").GetValue(frameEvent);
                    var sceneObject = objectMethod.Invoke(null, new object[] { i }) as UnityEngine.Object;
                    string label = (string)nameMethod.Invoke(null, new object[] { i });
                    csv.WriteLine($"{i + 1},{type},{Cell(label)},{Cell(sceneObject == null ? "" : sceneObject.name)}");
                }
            }

            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(2);
        }
    }

    private static string Cell(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
}
