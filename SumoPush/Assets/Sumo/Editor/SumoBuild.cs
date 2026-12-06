using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the two programs the final project needs. Menu: Sumo > Build ...
/// </summary>
public static class SumoBuild
{
    private const string ScenePath = "Assets/Sumo/Scenes/Sumo.unity";

    [MenuItem("Sumo/Build client (macOS)")]
    public static void BuildClientMac() => BuildClient(BuildTarget.StandaloneOSX, "Builds/SumoPush.app");

    [MenuItem("Sumo/Build client (Windows)")]
    public static void BuildClientWindows() => BuildClient(BuildTarget.StandaloneWindows64, "Builds/SumoPush.exe");

    [MenuItem("Sumo/Build dedicated server (macOS)")]
    public static void BuildServerMac() => BuildServer(BuildTarget.StandaloneOSX, "Builds/SumoServer.app");

    [MenuItem("Sumo/Build dedicated server (Windows)")]
    public static void BuildServerWindows() => BuildServer(BuildTarget.StandaloneWindows64, "Builds/SumoServer.exe");

    [MenuItem("Sumo/Build dedicated server (Linux)")]
    public static void BuildServerLinux() => BuildServer(BuildTarget.StandaloneLinux64, "Builds/SumoServer.x86_64");

    private static void BuildClient(BuildTarget target, string path)
    {
        Prepare(target, StandaloneBuildSubtarget.Player);
        Report(Run(target, path, StandaloneBuildSubtarget.Player), path);
    }

    private static void BuildServer(BuildTarget target, string path)
    {
        Prepare(target, StandaloneBuildSubtarget.Server);
        Report(Run(target, path, StandaloneBuildSubtarget.Server), path);
    }

    private static void Prepare(BuildTarget target, StandaloneBuildSubtarget subtarget)
    {
        BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
        EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
        EditorUserBuildSettings.standaloneBuildSubtarget = subtarget;
    }

    private static BuildReport Run(BuildTarget target, string path, StandaloneBuildSubtarget subtarget)
    {
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = target,
            // FishNet compiles its LatencySimulator only into development builds. The final
            // project requires a 150 ms RTT test, so every player is a development build.
            options = BuildOptions.Development,
            subtarget = (int)subtarget,
        };
        return BuildPipeline.BuildPlayer(options);
    }

    private static void Report(BuildReport report, string path)
    {
        BuildSummary summary = report.summary;
        Debug.Log($"[Sumo] Build {summary.result}: {path} ({summary.totalSize} bytes)");
        if (summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Sumo build failed: {summary.result} ({path})");
    }
}
