using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class HHMCourseBuild
{
    public static void Build()
    {
        string root = Environment.GetEnvironmentVariable("HHM_BUILD_ROOT");
        bool diagnosticOnly = Environment.GetEnvironmentVariable("HHM_DIAGNOSTIC_ONLY") == "1";
        bool previousTimings = PlayerSettings.enableFrameTimingStats;
        try
        {
            PlayerSettings.enableFrameTimingStats = true;
            if (!diagnosticOnly) BuildPlayer(root, "release", BuildOptions.None);
            BuildPlayer(root, "diagnostic", BuildOptions.Development);
        }
        finally
        {
            PlayerSettings.enableFrameTimingStats = previousTimings;
        }
    }

    private static void BuildPlayer(string root, string variant, BuildOptions options)
    {
        string directory = Path.Combine(root, variant);
        Directory.CreateDirectory(directory);
        var configuration = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = Path.Combine(directory, "HHM.exe"),
            target = BuildTarget.StandaloneWindows64,
            // Production builds from the Editor have no coursework instrumentation.
            extraScriptingDefines = new[] { "HHM_COURSE_BENCHMARK" },
            options = options
        };
        BuildReport report = BuildPipeline.BuildPlayer(configuration);
        File.WriteAllText(Path.Combine(root, variant + "-build-report.txt"),
            $"Result={report.summary.result}\nBytes={report.summary.totalSize}\nBuildTime={report.summary.totalTime}\n");
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"HHM {variant} build failed. See the Editor log.");
    }
}
