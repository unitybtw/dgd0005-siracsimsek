using System;
using System.IO;
using System.Reflection;
using FishNet.Component.Spawning;
using FishNet.Component.Transforming;
using FishNet.Editing;
using FishNet.Managing;
using FishNet.Managing.Client;
using FishNet.Managing.Object;
using FishNet.Managing.Server;
using FishNet.Managing.Statistic;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.UTP;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EchoSetup
{
    private const string ScenePath = "Assets/Echo/Scenes/EchoHunt.unity";
    private const string PlayerPrefabPath = "Assets/Echo/Prefabs/EchoPlayer.prefab";
    private const string BoltPrefabPath = "Assets/Echo/Prefabs/EchoBolt.prefab";
    private const string UnlitMatPath = "Assets/Echo/Materials/EchoUnlit.mat";

    private static void SetBool(UnityEngine.Object target, string property, bool value)
    {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(property);
        if (prop == null) throw new InvalidOperationException($"Property '{property}' not found on {target.GetType().Name}");
        prop.boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static void ConfigureNetworkTransform(GameObject go, bool clientAuthority)
    {
        var nt = go.AddComponent<NetworkTransform>();
        SetBool(nt, "_clientAuthoritative", clientAuthority);
        SetBool(nt, "_synchronizeRotation", false);
        SetBool(nt, "_synchronizeScale", false);
        var so = new SerializedObject(nt);
        so.FindProperty("_interpolation").intValue = 3;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(nt);
    }

    private static void SerializeNetworkObject(NetworkObject obj, bool sceneObject)
    {
        var method = typeof(NetworkObject).GetMethod("ReserializeEditorSetValues", BindingFlags.Instance | BindingFlags.NonPublic);
        method.Invoke(obj, new object[] { true, sceneObject });
        EditorUtility.SetDirty(obj);
    }

    [MenuItem("EchoHunt/Build Scene and Prefabs")]
    public static void BuildSceneAndAssets()
    {
        Directory.CreateDirectory("Assets/Echo/Scenes");
        Directory.CreateDirectory("Assets/Echo/Prefabs");
        Directory.CreateDirectory("Assets/Echo/Materials");

        // Keep URP Unlit shader referenced in builds.
        var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMatPath);
        if (unlit == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            unlit = new Material(shader);
            AssetDatabase.CreateAsset(unlit, UnlitMatPath);
        }

        // 1. Bolt Prefab
        var boltGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        boltGo.name = "EchoBolt";
        boltGo.transform.localScale = Vector3.one * 0.44f;
        boltGo.GetComponent<Renderer>().sharedMaterial = unlit;
        UnityEngine.Object.DestroyImmediate(boltGo.GetComponent<Collider>());
        var trail = boltGo.AddComponent<TrailRenderer>();
        trail.time = 0.22f;
        trail.startWidth = 0.24f;
        trail.endWidth = 0.02f;
        trail.sharedMaterial = unlit;
        boltGo.AddComponent<NetworkObject>();
        boltGo.AddComponent<EchoBolt>();
        ConfigureNetworkTransform(boltGo, false);
        SerializeNetworkObject(boltGo.GetComponent<NetworkObject>(), false);
        var boltPrefab = PrefabUtility.SaveAsPrefabAsset(boltGo, BoltPrefabPath).GetComponent<NetworkObject>();
        UnityEngine.Object.DestroyImmediate(boltGo);

        // 2. Player Prefab
        var playerGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        playerGo.name = "EchoPlayer";
        playerGo.transform.localScale = new Vector3(0.9f, 0.35f, 0.9f);
        playerGo.GetComponent<Renderer>().sharedMaterial = unlit;
        UnityEngine.Object.DestroyImmediate(playerGo.GetComponent<Collider>());

        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "AimNose";
        nose.transform.SetParent(playerGo.transform, false);
        nose.transform.localPosition = new Vector3(0.52f, 0.05f, 0f);
        nose.transform.localScale = new Vector3(0.45f, 0.55f, 0.26f);
        nose.GetComponent<Renderer>().sharedMaterial = unlit;
        UnityEngine.Object.DestroyImmediate(nose.GetComponent<Collider>());

        playerGo.AddComponent<NetworkObject>();
        ConfigureNetworkTransform(playerGo, false);
        var playerScript = playerGo.AddComponent<EchoPlayer>();
        playerScript.BoltPrefab = boltPrefab;
        SerializeNetworkObject(playerGo.GetComponent<NetworkObject>(), false);
        var playerPrefab = PrefabUtility.SaveAsPrefabAsset(playerGo, PlayerPrefabPath).GetComponent<NetworkObject>();
        UnityEngine.Object.DestroyImmediate(playerGo);

        // 3. Main Scene
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.SetPositionAndRotation(new Vector3(-2.6f, 20f, 0f), Quaternion.Euler(90f, 0f, 0f));
        cam.orthographic = true;
        cam.orthographicSize = 8.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.055f);
        camGo.AddComponent<AudioListener>();

        new GameObject("EchoArena").AddComponent<EchoArena>();

        var stateGo = new GameObject("EchoGameState");
        stateGo.AddComponent<NetworkObject>();
        stateGo.AddComponent<EchoGameState>();
        SerializeNetworkObject(stateGo.GetComponent<NetworkObject>(), true);

        var nmGo = new GameObject("NetworkManager");
        var utp = nmGo.AddComponent<UnityTransport>();
        utp.SetConnectionData("127.0.0.1", 7770, string.Empty);

        var tm = nmGo.AddComponent<TransportManager>();
        var tmSo = new SerializedObject(tm);
        tmSo.FindProperty("Transport").objectReferenceValue = utp;
        var simHostProp = tmSo.FindProperty("_latencySimulator._simulateHost");
        if (simHostProp != null) simHostProp.boolValue = false;
        tmSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(tm);

        var server = nmGo.AddComponent<ServerManager>();
        server.SetStartOnHeadless(false);
        nmGo.AddComponent<ClientManager>();

        var time = nmGo.AddComponent<TimeManager>();
        time.SetTickRate(30);

        var stats = nmGo.AddComponent<StatisticsManager>();
        var statsSo = new SerializedObject(stats);
        statsSo.FindProperty("_networkTraffic._enableMode").enumValueIndex = 1;
        statsSo.FindProperty("_networkTraffic._updateClient").boolValue = true;
        statsSo.FindProperty("_networkTraffic._updateServer").boolValue = true;
        statsSo.ApplyModifiedPropertiesWithoutUndo();

        var nm = nmGo.AddComponent<NetworkManager>();
        var spawner = nmGo.AddComponent<PlayerSpawner>();
        spawner.SetPlayerPrefab(playerPrefab);
        nmGo.AddComponent<EchoBootstrap>();

        var hudGo = new GameObject("EchoHud");
        hudGo.AddComponent<EchoHud>();
        hudGo.AddComponent<EchoProbe>();

        AssetDatabase.SaveAssets();
        RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        var collections = AssetDatabase.FindAssets("t:DefaultPrefabObjects");
        if (collections.Length > 0)
            nm.SpawnablePrefabs = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(AssetDatabase.GUIDToAssetPath(collections[0]));
        if (nm.SpawnablePrefabs == null)
            throw new InvalidOperationException("DefaultPrefabObjects was not generated.");

        // Save scene first so Scene.path is non-empty when FishNet computes SceneId!
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        var createIds = typeof(NetworkObject).GetMethod("CreateSceneId", BindingFlags.Static | BindingFlags.NonPublic);
        createIds.Invoke(null, new object[] { EditorSceneManager.GetActiveScene(), true, 0 });
        foreach (var obj in UnityEngine.Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
            SerializeNetworkObject(obj, true);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.productName = "EchoHunt";
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        AssetDatabase.SaveAssets();
        Debug.Log("[EchoSetup] EchoHunt scene, prefabs, 30 Hz NetworkManager, and UnityTransport ready.");
    }

    public static void BuildSceneAndClient()
    {
        BuildSceneAndAssets();
        BuildClient();
    }

    [MenuItem("EchoHunt/Build Standalone App (Dev)")]
    public static void BuildClient()
    {
        if (!File.Exists(ScenePath)) BuildSceneAndAssets();
        string outPath = GetArg("-buildPath", "/private/tmp/EchoClient.app");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Client build failed: {report.summary.result}");
        Debug.Log($"[EchoSetup] Built EchoHunt app -> {outPath}");
    }

    [MenuItem("EchoHunt/Build Dedicated Server (macOS)")]
    public static void BuildDedicatedServer()
    {
        if (!File.Exists(ScenePath)) BuildSceneAndAssets();
        string outPath = GetArg("-buildPath", "/private/tmp/EchoServer.app");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outPath,
            target = BuildTarget.StandaloneOSX,
            subtarget = (int)StandaloneBuildSubtarget.Server,
            options = BuildOptions.Development
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Dedicated Server build failed: {report.summary.result}");
        Debug.Log($"[EchoSetup] Built Dedicated Server -> {outPath}");
    }

    private static string GetArg(string flag, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, flag);
        return (i >= 0 && i + 1 < args.Length) ? args[i + 1] : fallback;
    }
}
