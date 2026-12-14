using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class EchoCameraRig : MonoBehaviour
{
    public static EchoCameraRig Instance { get; private set; }

    private static readonly Vector3 BasePosition = new Vector3(0f, 22.8f, -5.8f);
    private static readonly Vector3 LookTarget = new Vector3(0f, 0.1f, -0.35f);
    private static readonly Vector3 MenuPosition = new Vector3(-2.8f, 14.8f, -9.2f);
    private static readonly Vector3 MenuLookTarget = new Vector3(-2.6f, 0.6f, 0.2f);
    private float _menuAmbientPulseTimer = 1.4f;

    private float _shake;
    private float _chromaSpike;
    private ChromaticAberration _chroma;
    private Bloom _bloom;
    private float _baseBloom = 1.02f;
    private Vector3 _curPos;
    private Vector3 _curLook;

    private void Awake()
    {
        Instance = this;
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;

        SetupCameraAndPostProcessing();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void SetupCameraAndPostProcessing()
    {
        var cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.orthographic = false;
            cam.fieldOfView = 37f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 80f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.032f, 0.039f, 0.047f);
            _curPos = MenuPosition;
            _curLook = MenuLookTarget;
            transform.position = _curPos;
            transform.LookAt(_curLook);

            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCam.antialiasingQuality = AntialiasingQuality.High;
        }

        // Global URP Post-Processing Volume (HDR Bloom + ACES Tonemapping + Vignette + Dynamic Chromatic Aberration)
        var volGo = new GameObject("EchoPostVolume");
        volGo.transform.SetParent(transform, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        _bloom = profile.Add<Bloom>(true);
        _bloom.threshold.Override(0.92f);
        _bloom.intensity.Override(_baseBloom);
        _bloom.scatter.Override(0.60f);
        _bloom.highQualityFiltering.Override(true);

        var tonemap = profile.Add<Tonemapping>(true);
        tonemap.mode.Override(TonemappingMode.ACES);

        var vignette = profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.02f, 0.024f, 0.030f));
        vignette.intensity.Override(0.30f);
        vignette.smoothness.Override(0.48f);

        _chroma = profile.Add<ChromaticAberration>(true);
        _chroma.intensity.Override(0.015f);

        vol.profile = profile;
    }

    public static void Kick(float shakeAmount, float chromaAmount = 0.25f)
    {
        if (Instance == null) return;
        Instance._shake = Mathf.Min(0.85f, Instance._shake + shakeAmount);
        Instance._chromaSpike = Mathf.Min(0.65f, Instance._chromaSpike + chromaAmount);
    }

    private void LateUpdate()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;

        _shake = Mathf.MoveTowards(_shake, 0f, Time.unscaledDeltaTime * 2.4f);
        _chromaSpike = Mathf.MoveTowards(_chromaSpike, 0f, Time.unscaledDeltaTime * 1.9f);

        Vector3 offset = Vector3.zero;
        if (_shake > 0.001f)
        {
            float mag = _shake * _shake * 0.55f;
            offset = new Vector3(
                (Mathf.PerlinNoise(Time.unscaledTime * 42f, 0.3f) - 0.5f) * 2f * mag,
                (Mathf.PerlinNoise(0.7f, Time.unscaledTime * 42f) - 0.5f) * 1.2f * mag,
                (Mathf.PerlinNoise(Time.unscaledTime * 38f, 4.1f) - 0.5f) * 2f * mag
            );
        }

        Vector3 targetPos = BasePosition + offset;
        Vector3 targetLook = LookTarget + offset * 0.35f;

        // Cinematic low-angle hero showcase of the acoustic arena + Blender hunter crafts in the right 64% viewport on Main Menu
        if (EchoHud.IsOnMainMenu)
        {
            float t = Time.unscaledTime * 0.28f;
            targetPos = MenuPosition + new Vector3(Mathf.Sin(t) * 1.1f, Mathf.Cos(t * 0.7f) * 0.4f, Mathf.Cos(t * 0.55f) * 0.65f);
            targetLook = MenuLookTarget + new Vector3(Mathf.Sin(t * 0.6f) * 0.25f, 0f, Mathf.Cos(t * 0.5f) * 0.2f);
            _menuAmbientPulseTimer -= Time.unscaledDeltaTime;
            if (_menuAmbientPulseTimer <= 0f)
            {
                _menuAmbientPulseTimer = 3.6f;
                bool cyan = Mathf.Sin(Time.unscaledTime) >= 0f;
                Vector3 origin = cyan ? new Vector3(-2.3f, 0.25f, 1.15f) : new Vector3(3.2f, 0.25f, -0.95f);
                EchoSonarRing.Spawn(origin, EchoMode.ColorForSide(cyan ? 0 : 1), 0.45f, 10.5f, 1.45f, true);
            }
        }

        float blend = Mathf.Clamp01(Time.unscaledDeltaTime * 5.5f);
        _curPos = Vector3.Lerp(_curPos, targetPos, blend);
        _curLook = Vector3.Lerp(_curLook, targetLook, blend);

        transform.position = _curPos;
        transform.LookAt(_curLook);

        if (_chroma != null)
            _chroma.intensity.Override(0.015f + _chromaSpike);
        if (_bloom != null)
            _bloom.intensity.Override(_baseBloom + _chromaSpike * 0.75f);
    }
}
