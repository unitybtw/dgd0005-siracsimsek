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
    private const string CyanModelPath = "Assets/Echo/Models/EchoHunter_Cyan.fbx";
    private const string AmberModelPath = "Assets/Echo/Models/EchoHunter_Amber.fbx";
    private const string BoltModelPath = "Assets/Echo/Models/EchoBolt.fbx";
    private const string AudioDir = "Assets/Echo/Audio/";
    private const string FontsDir = "Assets/Echo/Fonts/";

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

    private static GameObject InstantiateModelUnder(string fbxPath, Transform parent, string name, Vector3 scale, Material lit, Material unlit)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (prefab == null)
            throw new InvalidOperationException($"Missing Blender FBX model at '{fbxPath}'.");
        var inst = UnityEngine.Object.Instantiate(prefab);
        inst.name = name;
        inst.transform.SetParent(parent, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        inst.transform.localScale = scale;
        foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(col);
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            bool isGlow = n.Contains("Glow") || n.Contains("Visor") || n.Contains("Core") || n.Contains("RingSpinner") || n.Contains("Outer") || n.Contains("Spear");
            r.sharedMaterial = isGlow ? unlit : lit;
        }
        return inst;
    }

    private static AudioClip LoadAudioClip(string filename)
    {
        string path = AudioDir + filename;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null)
            throw new InvalidOperationException($"Missing AudioClip asset at '{path}'.");
        return clip;
    }

    private static Font LoadFontAsset(string filename)
    {
        string path = FontsDir + filename;
        var font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font == null)
            throw new InvalidOperationException($"Missing Font asset at '{path}'.");
        return font;
    }

    [MenuItem("EchoHunt/Build Scene and Prefabs")]
    public static void BuildSceneAndAssets()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Directory.CreateDirectory("Assets/Echo/Scenes");
        Directory.CreateDirectory("Assets/Echo/Prefabs");
        Directory.CreateDirectory("Assets/Echo/Materials");

        // Keep URP Lit, Unlit, and Particles/Unlit shaders referenced in standalone builds.
        var unlit = EnsureMaterialAsset(UnlitMatPath, "Universal Render Pipeline/Unlit", "Sprites/Default");
        var lit = EnsureMaterialAsset(LitMatPath, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit");
        var particle = EnsureMaterialAsset(ParticleMatPath, "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");

        // 1. Blender-sculpted Plasma Spearhead Bolt Prefab + HDR trail + dynamic point light
        var boltGo = new GameObject("EchoBolt");
        InstantiateModelUnder(BoltModelPath, boltGo.transform, "BoltModel", Vector3.one * 1.22f, lit, unlit);

        var boltLightGo = new GameObject("BoltLight");
        boltLightGo.transform.SetParent(boltGo.transform, false);
        var boltLight = boltLightGo.AddComponent<Light>();
        boltLight.type = LightType.Point;
        boltLight.range = 5.0f;
        boltLight.intensity = 4.2f;

        var trail = boltGo.AddComponent<TrailRenderer>();
        trail.time = 0.24f;
        trail.startWidth = 0.26f;
        trail.endWidth = 0.01f;
        trail.sharedMaterial = particle;

        boltGo.AddComponent<NetworkObject>();
        ConfigureNetworkTransform(boltGo, false);
        boltGo.AddComponent<EchoBolt>();
        SerializeNetworkObject(boltGo.GetComponent<NetworkObject>(), false);
        var boltPrefab = PrefabUtility.SaveAsPrefabAsset(boltGo, BoltPrefabPath).GetComponent<NetworkObject>();
        UnityEngine.Object.DestroyImmediate(boltGo);

        // 2. Blender-sculpted Dual Stealth Hunter Drone Prefab (Side 0: Cyan Interceptor, Side 1: Amber Vanguard Striker)
        var playerGo = new GameObject("EchoPlayer");
        var visualRoot = new GameObject("VisualRoot").transform;
        visualRoot.SetParent(playerGo.transform, false);

        InstantiateModelUnder(CyanModelPath, visualRoot, "VisualCyan", Vector3.one * 1.12f, lit, unlit);
        var amberInst = InstantiateModelUnder(AmberModelPath, visualRoot, "VisualAmber", Vector3.one * 1.12f, lit, unlit);
        amberInst.SetActive(false);

        // Dynamic headlamp/core point light (auto-disabled when enemy is cloaked)
        var hunterLightGo = new GameObject("HunterLight");
        hunterLightGo.transform.SetParent(visualRoot, false);
        hunterLightGo.transform.localPosition = new Vector3(0f, 0.50f, 0f);
        var hunterLight = hunterLightGo.AddComponent<Light>();
        hunterLight.type = LightType.Point;
        hunterLight.range = 4.8f;
        hunterLight.intensity = 2.3f;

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
        cam.backgroundColor = new Color(0.032f, 0.039f, 0.047f);
        cam.transform.position = new Vector3(0f, 22.8f, -5.8f);
        cam.transform.LookAt(new Vector3(0f, 0.1f, -0.35f));
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<EchoCameraRig>();

        var arenaComp = new GameObject("EchoArena").AddComponent<EchoArena>();
        arenaComp.MenuCyanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CyanModelPath);
        arenaComp.MenuAmberPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AmberModelPath);
        EditorUtility.SetDirty(arenaComp);

        var audioComp = new GameObject("EchoAudio").AddComponent<EchoAudio>();
        audioComp.SonarPing = LoadAudioClip("sonar_ping.wav");
        audioComp.EchoLock = LoadAudioClip("echo_lock.wav");
        audioComp.PulseFire = LoadAudioClip("pulse_fire.wav");
        audioComp.WallSpark = LoadAudioClip("wall_spark.wav");
        audioComp.HunterTagged = LoadAudioClip("hunter_tagged.wav");
        audioComp.RoundWin = LoadAudioClip("round_win.wav");
        audioComp.CheatRefused = LoadAudioClip("cheat_refused.wav");
        audioComp.AmbientHum = LoadAudioClip("ambient_hum.wav");
        audioComp.UiHover = LoadAudioClip("ui_hover.wav");
        audioComp.UiClick = LoadAudioClip("ui_click.wav");
        EditorUtility.SetDirty(audioComp);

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
        var hudComp = hudGo.AddComponent<EchoHud>();
        hudComp.FontDisplayBold = LoadFontAsset("ChakraPetch-Bold.ttf");
        hudComp.FontDisplayMedium = LoadFontAsset("ChakraPetch-SemiBold.ttf");
        hudComp.FontMonoBold = LoadFontAsset("JetBrainsMono-Bold.ttf");
        hudComp.FontMonoMedium = LoadFontAsset("JetBrainsMono-Medium.ttf");
        EditorUtility.SetDirty(hudComp);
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

    private static (BuildTarget target, string defaultPath) GetPlatformBuildDefaults(bool dedicatedServer)
    {
        if (Application.platform == RuntimePlatform.WindowsEditor)
        {
            return (
                BuildTarget.StandaloneWindows64,
                dedicatedServer ? "Builds/EchoServer/EchoHuntServer.exe" : "Builds/EchoClient/EchoHunt.exe"
            );
        }
        if (Application.platform == RuntimePlatform.LinuxEditor)
        {
            return (
                BuildTarget.StandaloneLinux64,
                dedicatedServer ? "Builds/EchoServer/EchoHuntServer.x86_64" : "Builds/EchoClient/EchoHunt.x86_64"
            );
        }
        return (
            BuildTarget.StandaloneOSX,
            dedicatedServer ? "Builds/EchoServer.app" : "Builds/EchoClient.app"
        );
    }

    private static void EnsureParentDirectory(string path)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    [MenuItem("EchoHunt/Build Standalone App (Current OS)")]
    public static void BuildClient()
    {
        if (!File.Exists(ScenePath)) BuildSceneAndAssets();
        var (target, defaultPath) = GetPlatformBuildDefaults(dedicatedServer: false);
        string outPath = GetArg("-buildPath", defaultPath);
        EnsureParentDirectory(outPath);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outPath,
            target = target,
            options = BuildOptions.Development
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Client build failed: {report.summary.result}");
        Debug.Log($"[EchoSetup] Built EchoHunt app ({target}) -> {outPath}");
    }

    [MenuItem("EchoHunt/Build Dedicated Server (Current OS)")]
    public static void BuildDedicatedServer()
    {
        if (!File.Exists(ScenePath)) BuildSceneAndAssets();
        var (target, defaultPath) = GetPlatformBuildDefaults(dedicatedServer: true);
        string outPath = GetArg("-buildPath", defaultPath);
        EnsureParentDirectory(outPath);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outPath,
            target = target,
            subtarget = (int)StandaloneBuildSubtarget.Server,
            options = BuildOptions.Development
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Dedicated Server build failed: {report.summary.result}");
        Debug.Log($"[EchoSetup] Built Dedicated Server ({target}) -> {outPath}");
    }

    private static string GetArg(string flag, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, flag);
        return (i >= 0 && i + 1 < args.Length) ? args[i + 1] : fallback;
    }
}
