#if HHM_COURSE_BENCHMARK
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Profiling;
using Unity.Profiling.Memory;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(10000)]
internal sealed class HHMCourseBenchmark : MonoBehaviour
{
    private const float WarmupSeconds = 4;
    private const float MeasurementSeconds = 20;
    private static readonly string[] CounterNames =
    {
        "Draw Calls Count", "Batches Count", "GC Allocated In Frame", "Total Used Memory",
        "System Used Memory", "Texture Memory", "Gfx Used Memory", "Main Thread", "Render Thread",
        "Audio Used Memory"
    };

    private readonly FrameTiming[] timing = new FrameTiming[1];
    private readonly List<Sample> samples = new List<Sample>(65536);
    private readonly ProfilerRecorder[] counters = new ProfilerRecorder[CounterNames.Length];

    private struct Sample
    {
        public double elapsed, frame, cpu, gpu, main, render;
        public long drawCalls, batches, gc, unityMemory, systemMemory, textureMemory, gfxMemory;
        public long profileMain, profileRender, audioMemory;
        public ulong frameTimestamp;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartBenchmark()
    {
        string directory = Argument("-hhm-benchmark");
        if (string.IsNullOrEmpty(directory)) return;
        var runner = new GameObject("HHM coursework benchmark");
        DontDestroyOnLoad(runner);
        var benchmark = runner.AddComponent<HHMCourseBenchmark>();
        benchmark.StartCoroutine(benchmark.Run(directory));
    }

    private static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private IEnumerator Run(string directory)
    {
        Directory.CreateDirectory(directory);
        bool profile = Argument("-hhm-evidence") == "1";
        bool snapshot = Argument("-hhm-evidence") == "snap";
        bool interactionOnly = Argument("-hhm-evidence") == "micro";
        Application.runInBackground = true;
        Debug.developerConsoleEnabled = false;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        UnityEngine.Random.InitState(14700);
        var endOfFrame = new WaitForEndOfFrame();
        yield return endOfFrame;
        double firstMenuFrame = Time.realtimeSinceStartupAsDouble;
        File.WriteAllText(Path.Combine(directory, "first-frame.flag"), "");
        var menu = FindFirstObjectByType<MenuButtonController>();
        if (menu == null)
        {
            Fail(directory, "Main menu controller not found.");
            yield break;
        }
        if (profile) SaveScreenshot(Path.Combine(directory, "main-menu.png"));
        yield return new WaitForSecondsRealtime(1.5f);

        double requested = Time.realtimeSinceStartupAsDouble;
        menu.OnPlayButtonClicked();
        while (SceneManager.GetActiveScene().name != "SampleScene")
        {
            if (Time.realtimeSinceStartupAsDouble - requested > 60)
            {
                Fail(directory, "SampleScene did not load from the Play button.");
                yield break;
            }
            yield return null;
        }
        yield return endOfFrame;
        double firstGameFrame = Time.realtimeSinceStartupAsDouble;
        var player = FindFirstObjectByType<PlayerInteraction>();
        Camera camera = player == null ? null : player.GetComponentInChildren<Camera>();
        if (camera == null)
        {
            Fail(directory, "Gameplay camera not found.");
            yield break;
        }
        var controller = player.GetComponent<FirstPersonController>();
        controller.cameraCanMove = false;
        controller.playerCanMove = false;
        var torch = FindFirstObjectByType<TorchController>();
        if (torch == null)
        {
            Fail(directory, "Gameplay torch not found.");
            yield break;
        }
        torch.SetTorchEnabled(true);
        if (interactionOnly)
        {
            MeasureInteractionAllocations(directory, player);
            Application.Quit();
            yield break;
        }
        var origin = camera.transform.localPosition;
        var initialRotation = camera.transform.localRotation;

        var available = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
        Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(available);
        var names = new List<string>();
        foreach (var handle in available)
        {
            var description = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(handle);
            names.Add($"{description.Category.Name}/{description.Name} [{description.UnitType}]");
            int index = Array.IndexOf(CounterNames, description.Name);
            if (index >= 0 && !counters[index].Valid)
                counters[index] = ProfilerRecorder.StartNew(description.Category, description.Name);
        }
        names.Sort(StringComparer.Ordinal);
        File.WriteAllLines(Path.Combine(directory, "available-counters.txt"), names);
        double start = Time.realtimeSinceStartupAsDouble;
        while (Time.realtimeSinceStartupAsDouble - start < WarmupSeconds)
        {
            FrameTimingManager.CaptureFrameTimings();
            yield return endOfFrame;
        }

        if (profile) SetProfiler(Path.Combine(directory, "unity-profiler.raw"), true);
        bool recording = profile;
        start = Time.realtimeSinceStartupAsDouble;
        double elapsed = 0;
        while (elapsed < MeasurementSeconds)
        {
            float phase = (float)(elapsed / MeasurementSeconds) * 2f * Mathf.PI;
            camera.transform.localPosition = origin + new Vector3(Mathf.Sin(phase) * 0.18f, 0, 0);
            camera.transform.localRotation = initialRotation * Quaternion.Euler(0, 36f * Mathf.Sin(phase), 0);
            FrameTimingManager.CaptureFrameTimings();
            yield return endOfFrame;
            elapsed = Time.realtimeSinceStartupAsDouble - start;
            if (recording && elapsed >= 2)
            {
                SetProfiler(null, false);
                recording = false;
            }
            if (player == null || player.IsEndingRun)
            {
                if (recording) SetProfiler(null, false);
                Fail(directory, "The gameplay route was interrupted by a scene transition.");
                yield break;
            }
            bool valid = FrameTimingManager.GetLatestTimings(1, timing) == 1;
            var frame = valid ? timing[0] : default;
            samples.Add(new Sample
            {
                elapsed = elapsed, frame = Time.unscaledDeltaTime * 1000, cpu = frame.cpuFrameTime,
                gpu = frame.gpuFrameTime, main = frame.cpuMainThreadFrameTime,
                render = frame.cpuRenderThreadFrameTime, frameTimestamp = frame.frameStartTimestamp,
                drawCalls = ReadCounter(0), batches = ReadCounter(1), gc = ReadCounter(2),
                unityMemory = ReadCounter(3), systemMemory = ReadCounter(4), textureMemory = ReadCounter(5),
                gfxMemory = ReadCounter(6), profileMain = ReadCounter(7), profileRender = ReadCounter(8),
                audioMemory = ReadCounter(9)
            });
        }
        if (recording) SetProfiler(null, false);
        foreach (var counter in counters)
            if (counter.Valid) counter.Dispose();

        using (var csv = new StreamWriter(Path.Combine(directory, "frames.csv")))
        {
            csv.WriteLine("elapsed_s,frame_ms,cpu_ms,gpu_ms,cpu_main_ms,cpu_render_ms,frame_timestamp,draw_calls,batches,gc_bytes,unity_used_bytes,system_used_bytes,texture_bytes,gfx_used_bytes,profile_main_ns,profile_render_ns,audio_bytes");
            foreach (var s in samples)
                csv.WriteLine(FormattableString.Invariant(
                    $"{s.elapsed:F6},{s.frame:F5},{s.cpu:F5},{s.gpu:F5},{s.main:F5},{s.render:F5},{s.frameTimestamp},{s.drawCalls},{s.batches},{s.gc},{s.unityMemory},{s.systemMemory},{s.textureMemory},{s.gfxMemory},{s.profileMain},{s.profileRender},{s.audioMemory}"));
        }
        File.WriteAllText(Path.Combine(directory, "run.txt"), FormattableString.Invariant(
            $"engine={Application.unityVersion}\ndevelopment={Debug.isDebugBuild}\nscene=SampleScene\nresolution={Screen.width}x{Screen.height}\nquality={QualitySettings.names[QualitySettings.GetQualityLevel()]}\napi={SystemInfo.graphicsDeviceType}\ngpu={SystemInfo.graphicsDeviceName}\ncpu={SystemInfo.processorType}\nram_mib={SystemInfo.systemMemorySize}\nmenu_frame_ms={firstMenuFrame * 1000:F3}\nscene_first_frame_ms={(firstGameFrame - requested) * 1000:F3}\nroute_seconds={elapsed:F4}\norigin={origin}\nrotation={initialRotation}\ntorch=enabled\n"));

        if (profile)
        {
            SaveScreenshot(Path.Combine(directory, "sample-scene.png"));
            MeasureInteractionAllocations(directory, player);
        }
        if (snapshot)
        {
            bool complete = false;
            MemoryProfiler.TakeSnapshot(Path.Combine(directory, "sample-scene.snap"),
                (_, success) => { complete = true; if (!success) Debug.LogError("Memory snapshot failed."); },
                CaptureFlags.ManagedObjects | CaptureFlags.NativeObjects);
            double deadline = Time.realtimeSinceStartupAsDouble + 90;
            while (!complete && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        }
        Application.Quit();
    }

    private long ReadCounter(int index) => counters[index].Valid && counters[index].Count > 0
        ? counters[index].LastValue : -1;

    private static void SetProfiler(string path, bool enabled)
    {
        Profiler.enabled = false;
        if (enabled)
        {
            Profiler.logFile = path;
            Profiler.enableBinaryLog = true;
            Profiler.enabled = true;
            return;
        }

        Profiler.logFile = "";
        Profiler.enableBinaryLog = false;
    }

    private static void SaveScreenshot(string path)
    {
        RenderTexture.active = null;
        Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
        if (frame == null) return;
        File.WriteAllBytes(path, frame.EncodeToPNG());
        Destroy(frame);
    }

    private static void MeasureInteractionAllocations(string directory, PlayerInteraction player)
    {
        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        const int iterations = 10000;
        var doorField = typeof(PlayerInteraction).GetField("currentDoor", privateInstance);
        var getPrompt = (Func<string>)typeof(PlayerInteraction).GetMethod("GetPrompt", privateInstance)
            .CreateDelegate(typeof(Func<string>), player);
        var ordinaryDoor = new GameObject("Course benchmark ordinary door").AddComponent<DoorController>();
        var gate = new GameObject("Course benchmark ball-trigger door").AddComponent<ItemTriggerDoor>();
        gate.transform.position = new Vector3(0, -1000, 0);
        gate.triggerZone = gate.transform;

        doorField.SetValue(player, ordinaryDoor);
        getPrompt();
        var control = MeasureAllocations(16, () => GC.KeepAlive(new byte[4096]));
        var prompt = MeasureAllocations(iterations, () => getPrompt());
        bool closedPrompt = getPrompt().Contains("Открыть дверь");
        ordinaryDoor.isOpen = true;
        bool openPrompt = getPrompt().Contains("Закрыть дверь");
        doorField.SetValue(player, null);

        var obstacles = new GameObject("Course benchmark overlap obstacles");
        obstacles.transform.position = gate.transform.position;
        for (int i = 0; i < 32; i++)
        {
            var obstacle = new GameObject("Obstacle");
            obstacle.transform.SetParent(obstacles.transform, false);
            obstacle.AddComponent<BoxCollider>();
        }
        Physics.SyncTransforms();
        bool empty = !gate.IsTriggerItemReady;
        var ball = new GameObject("Course benchmark ball");
        ball.tag = gate.requiredTag;
        ball.transform.position = gate.transform.position;
        ball.AddComponent<SphereCollider>();
        Physics.SyncTransforms();
        bool found = gate.IsTriggerItemReady;
        var overlap = MeasureAllocations(iterations, () => { _ = gate.IsTriggerItemReady; });
        ball.transform.position += Vector3.right * (gate.triggerRadius + 2f);
        Physics.SyncTransforms();
        bool left = !gate.IsTriggerItemReady;
        File.WriteAllText(Path.Combine(directory, "interaction-gc.csv"), FormattableString.Invariant(
            $"case,iterations,allocation_events,allocation_bytes,behavior_ok\npositive_control,16,{control.events},{(control.bytes > 0 ? (long?)control.bytes : null)},{control.events >= 16}\nordinary_door_prompt,{iterations},{prompt.events},{(control.bytes > 0 ? (long?)prompt.bytes : null)},{closedPrompt && openPrompt}\nball_trigger_33_colliders,{iterations},{overlap.events},{(control.bytes > 0 ? (long?)overlap.bytes : null)},{empty && found && left}\n"));
        Destroy(ball);
        Destroy(obstacles);
        Destroy(gate.gameObject);
        Destroy(ordinaryDoor.gameObject);
    }

    private static (int events, long bytes) MeasureAllocations(int iterations, Action operation)
    {
        using var allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc",
            iterations * 8, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        using var bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        long start = bytes.CurrentValue;
        for (int i = 0; i < iterations; i++) operation();
        long allocated = bytes.CurrentValue - start;
        allocations.Stop();
        return (allocations.Count, allocated);
    }

    private static void Fail(string directory, string reason)
    {
        File.WriteAllText(Path.Combine(directory, "failed.txt"), reason);
        Debug.LogError(reason);
        Application.Quit(2);
    }
}
#endif
