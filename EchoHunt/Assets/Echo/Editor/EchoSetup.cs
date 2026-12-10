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
    private const string LitMatPath = "Assets/Echo/Materials/EchoLit.mat";
    private const string ParticleMatPath = "Assets/Echo/Materials/EchoParticle.mat";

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

    private static Material EnsureMaterialAsset(string path, string primaryShader, string fallbackShader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find(primaryShader) ?? Shader.Find(fallbackShader) ?? Shader.Find("Sprites/Default");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    private static GameObject AddVisualPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 rot, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    [MenuItem("EchoHunt/Build Scene and Prefabs")]
    public static void BuildSceneAndAssets()
    {
        Directory.CreateDirectory("Assets/Echo/Scenes");
        Directory.CreateDirectory("Assets/Echo/Prefabs");
        Directory.CreateDirectory("Assets/Echo/Materials");

        // Keep URP Lit, Unlit, and Particles/Unlit shaders referenced in standalone builds.
        var unlit = EnsureMaterialAsset(UnlitMatPath, "Universal Render Pipeline/Unlit", "Sprites/Default");
        var lit = EnsureMaterialAsset(LitMatPath, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit");
        var particle = EnsureMaterialAsset(ParticleMatPath, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");

        // 1. AAA Plasma Bolt Prefab (HDR outer aura + white-hot core + HDR trail + dynamic point light)
        var boltGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        boltGo.name = "EchoBolt";
        boltGo.transform.localScale = Vector3.one * 0.42f;
        boltGo.GetComponent<Renderer>().sharedMaterial = unlit;
        UnityEngine.Object.DestroyImmediate(boltGo.GetComponent<Collider>());

        AddVisualPart(boltGo.transform, "BoltCore", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.one * 0.56f, unlit);

        var boltLightGo = new GameObject("BoltLight");
        boltLightGo.transform.SetParent(boltGo.transform, false);
        var boltLight = boltLightGo.AddComponent<Light>();
        boltLight.type = LightType.Point;
        boltLight.range = 5.0f;
        boltLight.intensity = 4.2f;

        var trail = boltGo.AddComponent<TrailRenderer>();
        trail.time = 0.24f;
        trail.startWidth = 0.28f;
        trail.endWidth = 0.01f;
        trail.sharedMaterial = particle;

        boltGo.AddComponent<NetworkObject>();
        ConfigureNetworkTransform(boltGo, false);
        boltGo.AddComponent<EchoBolt>();
        SerializeNetworkObject(boltGo.GetComponent<NetworkObject>(), false);
        var boltPrefab = PrefabUtility.SaveAsPrefabAsset(boltGo, BoltPrefabPath).GetComponent<NetworkObject>();
        UnityEngine.Object.DestroyImmediate(boltGo);

        // 2. AAA Stealth Hunter Drone Prefab (multi-part 3D chassis + HDR core + stealth wings + plasma emitter + spinning halo + dynamic light)
        var playerGo = new GameObject("EchoPlayer");
        var visualRoot = new GameObject("VisualRoot").transform;
        visualRoot.SetParent(playerGo.transform, false);

        // Metallic body chassis
        AddVisualPart(visualRoot, "Chassis", PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.86f, 0.16f, 0.86f), lit);
        // Glowing HDR core sphere
        AddVisualPart(visualRoot, "CoreOrb", PrimitiveType.Sphere, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.46f, 0.46f, 0.46f), unlit);
        // Forward-swept twin stealth wings
        AddVisualPart(visualRoot, "FinLeft", PrimitiveType.Cube, new Vector3(-0.34f, 0.04f, 0.12f), new Vector3(0f, 18f, -8f), new Vector3(0.24f, 0.10f, 0.68f), lit);
        AddVisualPart(visualRoot, "FinRight", PrimitiveType.Cube, new Vector3(0.34f, 0.04f, 0.12f), new Vector3(0f, -18f, 8f), new Vector3(0.24f, 0.10f, 0.68f), lit);
        // Glowing forward pulse barrel
        AddVisualPart(visualRoot, "AimNose", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.48f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.42f), unlit);
        // Rotating holographic energy stabilizer bar
        AddVisualPart(visualRoot, "RingSpinner", PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(1.12f, 0.04f, 0.10f), unlit);

        // Dynamic headlamp/core point light (auto-disabled when enemy is cloaked)
        var hunterLightGo = new GameObject("HunterLight");
        hunterLightGo.transform.SetParent(visualRoot, false);
        hunterLightGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        var hunterLight = hunterLightGo.AddComponent<Light>();
        hunterLight.type = LightType.Point;
        hunterLight.range = 4.8f;
        hunterLight.intensity = 2.2f;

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
        cam.orthographic = false;
        cam.fieldOfView = 37f;
        cam.allowHDR = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.014f, 0.020f, 0.038f);
        cam.transform.position = new Vector3(-2.85f, 25.2f, -6.2f);
        cam.transform.LookAt(new Vector3(-2.75f, 0.1f, -0.35f));
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<EchoCameraRig>();

        new GameObject("EchoArena").AddComponent<EchoArena>();
        new GameObject("EchoAudio").AddComponent<EchoAudio>();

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
        Debug.Log("[EchoSetup] AAA EchoHunt scene, 3D stealth drones, URP HDR shaders, and 30 Hz NetworkManager ready.");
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
