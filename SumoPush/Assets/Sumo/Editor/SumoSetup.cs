using System.IO;
using System.Reflection;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Rebuilds the whole Sumo Push scene from code, so the submission can be regenerated.
/// Menu: Sumo > Rebuild scene.
/// </summary>
public static class SumoSetup
{
    private const string ScenePath = "Assets/Sumo/Scenes/Sumo.unity";

    [MenuItem("Sumo/Rebuild scene")]
    public static void Rebuild()
    {
        Directory.CreateDirectory("Assets/Sumo/Materials");
        Directory.CreateDirectory("Assets/Sumo/Scenes");
        AssetDatabase.Refresh();

        Material platformMaterial = MakeMaterial("Assets/Sumo/Materials/SumoPlatform.mat", new Color(0.07f, 0.09f, 0.14f), 0.2f);
        Material rimMaterial = MakeMaterial("Assets/Sumo/Materials/SumoRim.mat", new Color(0.55f, 0.62f, 0.75f), 0.5f);
        Material ringMaterial = MakeMaterial("Assets/Sumo/Materials/SumoRing.mat", new Color(0.25f, 0.62f, 1f), 0.6f, glow: 2.2f);
        Material markerMaterial = MakeMaterial("Assets/Sumo/Materials/SumoMarker.mat", new Color(0.85f, 0.9f, 1f), 0.6f, glow: 1.4f);
        Material groundMaterial = MakeMaterial("Assets/Sumo/Materials/SumoGround.mat", new Color(0.02f, 0.025f, 0.04f), 0.05f);
        Material trailMaterial = MakeTrailMaterial("Assets/Sumo/Materials/SumoTrail.mat");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ConfigureLighting();

        // Camera: one fixed view of the whole platform, identical on every client.
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 11.5f, -9.5f);
        cameraObject.transform.LookAt(new Vector3(0f, 0.3f, 0f));
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 55f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.015f, 0.02f, 0.035f);
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<SumoCamera>();
        var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = true;

        var lightObject = new GameObject("Sun");
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.color = new Color(1f, 0.96f, 0.9f);
        light.shadows = LightShadows.Soft;
        lightObject.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

        var fillObject = new GameObject("Rim Light");
        var fill = fillObject.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.6f;
        fill.color = new Color(0.35f, 0.55f, 1f);
        fillObject.transform.rotation = Quaternion.Euler(28f, 145f, 0f);

        // Platform, glowing rim, inner ring, centre mark and edge markers.
        var platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        platform.name = "Platform";
        platform.transform.localScale = new Vector3(SumoArena.Radius * 2f, 0.15f, SumoArena.Radius * 2f);
        platform.transform.position = new Vector3(0f, -0.15f, 0f);
        platform.GetComponent<Renderer>().sharedMaterial = platformMaterial;
        Object.DestroyImmediate(platform.GetComponent<Collider>());

        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rim.name = "Rim";
        rim.transform.localScale = new Vector3(SumoArena.Radius * 2f + 0.7f, 0.05f, SumoArena.Radius * 2f + 0.7f);
        rim.transform.position = new Vector3(0f, -0.07f, 0f);
        rim.GetComponent<Renderer>().sharedMaterial = rimMaterial;
        Object.DestroyImmediate(rim.GetComponent<Collider>());

        MakeDisc("Ring", SumoArena.Radius - 0.35f, 0.012f, 0.02f, ringMaterial);
        MakeDisc("Centre Mark", 0.9f, 0.012f, 0.02f, markerMaterial);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 2f / 8f;
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Edge Marker";
            marker.transform.localScale = new Vector3(1.1f, 0.02f, 0.14f);
            marker.transform.position = new Vector3(Mathf.Cos(angle) * (SumoArena.Radius - 0.55f), 0.02f,
                Mathf.Sin(angle) * (SumoArena.Radius - 0.55f));
            marker.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            Object.DestroyImmediate(marker.GetComponent<Collider>());
        }

        // A dark floor far below gives the drop depth.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Void";
        ground.transform.localScale = new Vector3(8f, 1f, 8f);
        ground.transform.position = new Vector3(0f, -7f, 0f);
        ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        Object.DestroyImmediate(ground.GetComponent<Collider>());

        SumoPlayer blue = MakePlayer("Blue", 0, SumoArena.BlueSpawn, trailMaterial);
        SumoPlayer orange = MakePlayer("Orange", 1, SumoArena.OrangeSpawn, trailMaterial);

        var gameObject = new GameObject("Game");
        var gameNetworkObject = gameObject.AddComponent<NetworkObject>();
        var game = gameObject.AddComponent<SumoGame>();
        game.Blue = blue;
        game.Orange = orange;

        var managerObject = new GameObject("NetworkManager");
        var tugboat = managerObject.AddComponent<Tugboat>();
        tugboat.SetPort(7770);
        tugboat.SetClientAddress("localhost");
        var transportManager = managerObject.AddComponent<TransportManager>();
        transportManager.Transport = tugboat;
        // NetworkManager creates Server/Client/Time managers at runtime with the defaults we
        // want: 30 ticks per second and StartOnHeadless enabled for server builds.
        managerObject.AddComponent<NetworkManager>();
        managerObject.AddComponent<SumoBootstrap>();
        managerObject.AddComponent<SumoBot>();
        managerObject.AddComponent<SumoHud>();
        managerObject.AddComponent<SumoSfx>();

        MakePostProcessing();

        SerializeNetworkObject(gameNetworkObject, true);
        SerializeNetworkObject(blue.GetComponent<NetworkObject>(), true);
        SerializeNetworkObject(orange.GetComponent<NetworkObject>(), true);
        AssignSceneIds(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Sumo] Scene written to {ScenePath}; transport = {tugboat.GetType().Name}.");
    }

    private static void ConfigureLighting()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.14f, 0.16f, 0.22f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.022f;
        RenderSettings.fogColor = new Color(0.015f, 0.02f, 0.035f);
        RenderSettings.skybox = null;
    }

    private static void MakePostProcessing()
    {
        const string profilePath = "Assets/Sumo/Materials/SumoPost.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(0.9f);
        bloom.threshold.Override(0.9f);
        bloom.scatter.Override(0.6f);

        if (!profile.TryGet(out Vignette vignette)) vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.35f);
        vignette.smoothness.Override(0.4f);

        if (!profile.TryGet(out ColorAdjustments adjustments)) adjustments = profile.Add<ColorAdjustments>(true);
        adjustments.contrast.Override(12f);
        adjustments.saturation.Override(15f);

        if (!profile.TryGet(out Tonemapping tonemapping)) tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.Override(TonemappingMode.ACES);

        EditorUtility.SetDirty(profile);

        var volumeObject = new GameObject("Post Processing");
        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.profile = profile;
    }

    private static void MakeDisc(string name, float radius, float height, float y, Material material)
    {
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = name;
        disc.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
        disc.transform.position = new Vector3(0f, y, 0f);
        disc.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(disc.GetComponent<Collider>());
    }

    private static SumoPlayer MakePlayer(string name, int slot, Vector3 spawn, Material trailMaterial)
    {
        var playerObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        playerObject.name = name;
        playerObject.transform.position = spawn;
        playerObject.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
        Object.DestroyImmediate(playerObject.GetComponent<Collider>());

        var renderer = playerObject.GetComponent<Renderer>();
        var networkObject = playerObject.AddComponent<NetworkObject>();
        var networkTransform = playerObject.AddComponent<NetworkTransform>();
        var serialized = new SerializedObject(networkTransform);
        serialized.FindProperty("_clientAuthoritative").boolValue = false;
        serialized.FindProperty("_synchronizeRotation").boolValue = false;
        serialized.FindProperty("_synchronizeScale").boolValue = false;
        serialized.FindProperty("_interpolation").intValue = 2;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var trail = playerObject.AddComponent<TrailRenderer>();
        trail.time = 0.22f;
        trail.startWidth = 0.5f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.1f;
        trail.sharedMaterial = trailMaterial;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;

        var player = playerObject.AddComponent<SumoPlayer>();
        player.slot = slot;
        player.bodyRenderer = renderer;
        player.networkTransform = networkTransform;
        player.trail = trail;
        return player;
    }

    private static void SerializeNetworkObject(NetworkObject networkObject, bool sceneObject)
    {
        // Match FishNet's own Reserialize NetworkObjects utility before saving generated assets.
        MethodInfo method = typeof(NetworkObject).GetMethod("ReserializeEditorSetValues",
            BindingFlags.Instance | BindingFlags.NonPublic);
        method?.Invoke(networkObject, new object[] { true, sceneObject });
        EditorUtility.SetDirty(networkObject);
    }

    /// <summary>
    /// Forces FishNet's own scene-id pass. The per-object call is time-throttled, so when a
    /// scene is generated from scratch the ids can stay at 0; this guarantees they are written.
    /// </summary>
    private static void AssignSceneIds(Scene scene)
    {
        MethodInfo create = typeof(NetworkObject).GetMethod("CreateSceneId",
            BindingFlags.Static | BindingFlags.NonPublic, null,
            new[] { typeof(Scene), typeof(bool), typeof(int).MakeByRefType() }, null);
        create?.Invoke(null, new object[] { scene, true, 0 });
    }

    private static Material MakeMaterial(string path, Color color, float smoothness, float glow = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        material.SetFloat("_Smoothness", smoothness);
        if (glow > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>Transparent unlit material for the dash trail.</summary>
    private static Material MakeTrailMaterial(string path)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f); // transparent
        material.SetFloat("_Blend", 0f);   // alpha
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }
}
