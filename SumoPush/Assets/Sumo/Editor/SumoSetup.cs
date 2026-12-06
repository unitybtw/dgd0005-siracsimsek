using System.Collections.Generic;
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
        Material ringMaterial = MakeMaterial("Assets/Sumo/Materials/SumoRing.mat", new Color(0.25f, 0.62f, 1f), 0.6f, glow: 1.2f);
        Material markerMaterial = MakeMaterial("Assets/Sumo/Materials/SumoMarker.mat", new Color(0.85f, 0.9f, 1f), 0.6f, glow: 0.7f);
        Material groundMaterial = MakeMaterial("Assets/Sumo/Materials/SumoGround.mat", new Color(0.02f, 0.025f, 0.04f), 0.05f);
        Material trailMaterial = MakeTrailMaterial("Assets/Sumo/Materials/SumoTrail.mat");
        Material bodyMaterial = MakeMaterial("Assets/Sumo/Materials/SumoBody.mat", Color.white, 0.55f);
        Material beltMaterial = MakeMaterial("Assets/Sumo/Materials/SumoBelt.mat", new Color(0.95f, 0.8f, 0.35f), 0.6f, glow: 0.5f);
        Material hairMaterial = MakeMaterial("Assets/Sumo/Materials/SumoHair.mat", new Color(0.06f, 0.05f, 0.05f), 0.3f);
        Material woodMaterial = MakeMaterial("Assets/Sumo/Materials/SumoWood.mat", new Color(0.65f, 0.16f, 0.1f), 0.35f);
        Material glowMaterial = MakeMaterial("Assets/Sumo/Materials/SumoLantern.mat", new Color(1f, 0.75f, 0.35f), 0.6f, glow: 3f);
        Material stoneMaterial = MakeMaterial("Assets/Sumo/Materials/SumoStone.mat", new Color(0.35f, 0.36f, 0.4f), 0.25f);
        Material roofMaterial = MakeMaterial("Assets/Sumo/Materials/SumoRoof.mat", new Color(0.08f, 0.07f, 0.08f), 0.35f);
        Material crowdMaterial = MakeMaterial("Assets/Sumo/Materials/SumoCrowd.mat", new Color(0.05f, 0.06f, 0.09f), 0.1f);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ConfigureLighting();

        // Camera: one fixed view of the whole platform, identical on every client.
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 10f, -10.5f);
        cameraObject.transform.LookAt(new Vector3(0f, 0.6f, 0f));
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 50f;
        camera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.015f, 0.02f, 0.035f);
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<SumoCamera>();
        var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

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

        // A ring of dark silhouettes reads as an audience in the fog.
        for (int i = 0; i < 48; i++)
        {
            float angle = i * Mathf.PI * 2f / 48f;
            float radius = 9.6f + Mathf.Sin(i * 12.9898f) * 0.35f;
            var spectator = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spectator.name = "Spectator";
            float height = 0.9f + Mathf.Abs(Mathf.Sin(i * 7.31f)) * 0.5f;
            spectator.transform.localScale = new Vector3(0.42f, height, 0.42f);
            spectator.transform.position = new Vector3(Mathf.Cos(angle) * radius, -1.6f + height, Mathf.Sin(angle) * radius);
            spectator.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg - 90f, 0f);
            var spectatorRenderer = spectator.GetComponent<Renderer>();
            spectatorRenderer.sharedMaterial = crowdMaterial;
            spectatorRenderer.shadowCastingMode = ShadowCastingMode.Off;
            spectatorRenderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(spectator, StaticEditorFlags.BatchingStatic);
            Object.DestroyImmediate(spectator.GetComponent<Collider>());
        }

        // The courtyard grounds the crowd, the torii and the lanterns instead of leaving them
        // hovering over the void, and the pedestal lifts the ring like a real dohyo.
        var courtyard = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        courtyard.name = "Courtyard";
        courtyard.transform.localScale = new Vector3(26f, 0.1f, 26f);
        courtyard.transform.position = new Vector3(0f, -1.7f, 0f);
        courtyard.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        Object.DestroyImmediate(courtyard.GetComponent<Collider>());

        var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedestal.name = "Pedestal";
        pedestal.transform.localScale = new Vector3(12.6f, 0.8f, 12.6f);
        pedestal.transform.position = new Vector3(0f, -0.8f, 0f);
        pedestal.GetComponent<Renderer>().sharedMaterial = platformMaterial;
        Object.DestroyImmediate(pedestal.GetComponent<Collider>());

        // A dark floor far below gives the drop depth.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Void";
        ground.transform.localScale = new Vector3(8f, 1f, 8f);
        ground.transform.position = new Vector3(0f, -7f, 0f);
        ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        Object.DestroyImmediate(ground.GetComponent<Collider>());

        SumoPlayer blue = MakePlayer("Blue", 0, SumoArena.BlueSpawn, trailMaterial, bodyMaterial, beltMaterial, hairMaterial);
        SumoPlayer orange = MakePlayer("Orange", 1, SumoArena.OrangeSpawn, trailMaterial, bodyMaterial, beltMaterial, hairMaterial);

        // Shrine props around the ring (skipped if the models are not present).
        PlaceProp("Torii", "Assets/Sumo/Models/Torii.fbx", new Vector3(0f, -1.6f, 9.5f),
            Quaternion.Euler(0f, 180f, 0f), 6.5f, woodMaterial, "roof", roofMaterial);
        for (int i = 0; i < 8; i++)
        {
            float angle = (i + 0.5f) * Mathf.PI * 0.25f;
            PlaceProp("Lantern", "Assets/Sumo/Models/Lantern.fbx",
                new Vector3(Mathf.Cos(angle) * 8.6f, -1.6f, Mathf.Sin(angle) * 8.6f),
                Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + 90f, 0f), 1.8f, stoneMaterial, "glow", glowMaterial);
        }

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
        managerObject.AddComponent<SumoMenu>();
        managerObject.AddComponent<SumoPerformance>();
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
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            const string skyPath = "Assets/Sumo/Materials/SumoSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(skyShader);
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.shader = skyShader;
            sky.SetFloat("_SunDisk", 0f);
            sky.SetFloat("_AtmosphereThickness", 0.8f);
            sky.SetColor("_SkyTint", new Color(0.16f, 0.2f, 0.38f));
            sky.SetColor("_GroundColor", new Color(0.02f, 0.025f, 0.04f));
            sky.SetFloat("_Exposure", 0.9f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }
        else
        {
            RenderSettings.skybox = null;
        }
    }

    private static void MakePostProcessing()
    {
        const string profilePath = "Assets/Sumo/Materials/SumoPost.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);

        // A profile created by an older builder can contain null components (they were never
        // saved as sub-assets) and would throw every frame once assigned. Rebuild it cleanly.
        if (profile != null)
        {
            foreach (VolumeComponent component in profile.components)
            {
                if (component == null)
                {
                    AssetDatabase.DeleteAsset(profilePath);
                    profile = null;
                    break;
                }
            }
        }
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.intensity.Override(0.55f);
        bloom.threshold.Override(0.9f);
        bloom.scatter.Override(0.6f);

        if (!profile.TryGet(out Vignette vignette))
        {
            vignette = profile.Add<Vignette>(true);
            AssetDatabase.AddObjectToAsset(vignette, profile);
        }
        vignette.intensity.Override(0.35f);
        vignette.smoothness.Override(0.4f);

        if (!profile.TryGet(out ColorAdjustments adjustments))
        {
            adjustments = profile.Add<ColorAdjustments>(true);
            AssetDatabase.AddObjectToAsset(adjustments, profile);
        }
        adjustments.contrast.Override(12f);
        adjustments.saturation.Override(15f);

        if (!profile.TryGet(out Tonemapping tonemapping))
        {
            tonemapping = profile.Add<Tonemapping>(true);
            AssetDatabase.AddObjectToAsset(tonemapping, profile);
        }
        tonemapping.mode.Override(TonemappingMode.ACES);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volumeObject = new GameObject("Post Processing");
        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        // sharedProfile is the serialized field; the `profile` setter only holds a runtime
        // copy that is lost on the next domain reload.
        volume.sharedProfile = profile;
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

    private static SumoPlayer MakePlayer(string name, int slot, Vector3 spawn, Material trailMaterial,
        Material bodyMaterial, Material beltMaterial, Material hairMaterial)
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
        SetBool(serialized, "_clientAuthoritative", false);
        SetBool(serialized, "_synchronizeRotation", false);
        SetBool(serialized, "_synchronizeScale", false);
        SetInt(serialized, "_interpolation", 2);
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

        GameObject model = AttachModel(playerObject, "Assets/Sumo/Models/SumoWrestler.fbx",
            bodyMaterial, beltMaterial, hairMaterial, out List<Renderer> tinted);
        if (model != null)
        {
            renderer.enabled = false;
            player.modelRenderers = tinted.ToArray();
            player.modelRoot = model.transform;
        }
        return player;
    }

    /// <summary>
    /// Instantiates a modelled asset as a child, strips its colliders, scales it to a target
    /// height and drops it onto the parent's feet. Returns the renderers that should be
    /// tinted with the team colour (an empty list when the model is missing).
    /// </summary>
    private static GameObject AttachModel(GameObject parent, string path,
        Material bodyMaterial, Material beltMaterial, Material hairMaterial, out List<Renderer> tinted)
    {
        tinted = new List<Renderer>();
        if (!File.Exists(path)) return null;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) return null;

        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        model.transform.SetParent(parent.transform, false);
        model.transform.localPosition = Vector3.zero;
        // Keep the rotation baked by the FBX importer (Blender Z-up -> Unity Y-up); resetting
        // it lays the model on its side.
        foreach (var collider in model.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(collider);

        if (CombinedBounds(model, out Bounds before) && before.size.y > 0.001f)
        {
            float targetWorldHeight = 1.75f;
            float scale = targetWorldHeight / (before.size.y);
            model.transform.localScale *= scale;
            if (CombinedBounds(model, out Bounds after))
            {
                // The capsule root sits at the body centre; put the model's feet on the platform.
                float desiredFeet = parent.transform.position.y - 1.05f;
                model.transform.position += Vector3.up * (desiredFeet - after.min.y);
                Debug.Log($"[Sumo] {path}: raw height {before.size.y:0.00}, scaled {after.size.y:0.00}, feet {desiredFeet:0.00}.");
            }
        }

        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            // Every material slot matters: the wrestler has body, belt and hair materials.
            Material[] materials = renderer.sharedMaterials;
            bool isBody = false;
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = Resolve(materials[i], bodyMaterial, ("belt", beltMaterial), ("hair", hairMaterial));
                if (materials[i] == bodyMaterial) isBody = true;
            }
            renderer.sharedMaterials = materials;
            if (isBody) tinted.Add(renderer);
        }
        return model;
    }

    private static bool CombinedBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds();
        bool first = true;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (first) { bounds = renderer.bounds; first = false; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return !first;
    }

    private static Material Resolve(Material source, Material fallback, params (string keyword, Material material)[] rules)
    {
        string name = source != null ? source.name.ToLowerInvariant() : string.Empty;
        foreach ((string keyword, Material material) in rules)
            if (name.Contains(keyword)) return material;
        return fallback;
    }

    private static void PlaceProp(string name, string path, Vector3 position, Quaternion rotation, float height,
        Material material, string accentKeyword, Material accentMaterial)
    {
        if (!File.Exists(path)) return;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) return;
        var prop = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        prop.name = name;
        prop.transform.position = position;
        // Compose the yaw with the importer's axis conversion instead of replacing it;
        // overwriting it lays the FBX on its side.
        prop.transform.rotation = rotation * prop.transform.rotation;
        foreach (var collider in prop.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(collider);
        if (CombinedBounds(prop, out Bounds bounds) && bounds.size.y > 0.001f)
            prop.transform.localScale *= height / bounds.size.y;
        foreach (var renderer in prop.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                materials[i] = Resolve(materials[i], material, (accentKeyword, accentMaterial));
            renderer.sharedMaterials = materials;
        }
    }

    private static void SerializeNetworkObject(NetworkObject networkObject, bool sceneObject)
    {
        // Match FishNet's own Reserialize NetworkObjects utility before saving generated assets.
        MethodInfo method = typeof(NetworkObject).GetMethod("ReserializeEditorSetValues",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
        {
            Debug.LogError("[Sumo] FishNet changed: NetworkObject.ReserializeEditorSetValues not found.");
            return;
        }
        method.Invoke(networkObject, new object[] { true, sceneObject });
        EditorUtility.SetDirty(networkObject);
    }

    private static void SetBool(SerializedObject serialized, string property, bool value)
    {
        SerializedProperty found = serialized.FindProperty(property);
        if (found == null)
        {
            Debug.LogError($"[Sumo] NetworkTransform has no property '{property}' - FishNet version changed.");
            return;
        }
        found.boolValue = value;
    }

    private static void SetInt(SerializedObject serialized, string property, int value)
    {
        SerializedProperty found = serialized.FindProperty(property);
        if (found == null)
        {
            Debug.LogError($"[Sumo] NetworkTransform has no property '{property}' - FishNet version changed.");
            return;
        }
        found.intValue = value;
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
        if (create == null)
        {
            Debug.LogError("[Sumo] FishNet changed: NetworkObject.CreateSceneId not found; scene ids may stay 0.");
            return;
        }
        create.Invoke(null, new object[] { scene, true, 0 });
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
        Shader shader = Shader.Find("Sumo/Trail");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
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
