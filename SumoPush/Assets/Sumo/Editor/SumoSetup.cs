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

        Material platformMaterial = MakeMaterial("Assets/Sumo/Materials/SumoPlatform.mat", new Color(0.09f, 0.11f, 0.17f), 0.15f);
        Material rimMaterial = MakeMaterial("Assets/Sumo/Materials/SumoRim.mat", new Color(0.55f, 0.62f, 0.75f), 0.35f);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Camera: one fixed view of the whole platform, identical on every client.
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        camera.fieldOfView = 55f;
        camera.transform.position = new Vector3(0f, 11.5f, -9.5f);
        camera.transform.LookAt(new Vector3(0f, 0.3f, 0f));

        var lightObject = new GameObject("Sun");
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.25f;
        light.color = new Color(1f, 0.96f, 0.9f);
        lightObject.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

        // Platform and rim.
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

        SumoPlayer blue = MakePlayer("Blue", 0, SumoArena.BlueSpawn);
        SumoPlayer orange = MakePlayer("Orange", 1, SumoArena.OrangeSpawn);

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

    private static SumoPlayer MakePlayer(string name, int slot, Vector3 spawn)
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

        var player = playerObject.AddComponent<SumoPlayer>();
        player.slot = slot;
        player.bodyRenderer = renderer;
        player.networkTransform = networkTransform;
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

    private static Material MakeMaterial(string path, Color color, float smoothness)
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
        EditorUtility.SetDirty(material);
        return material;
    }
}
