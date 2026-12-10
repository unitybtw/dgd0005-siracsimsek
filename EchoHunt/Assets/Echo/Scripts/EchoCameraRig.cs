using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class EchoCameraRig : MonoBehaviour
{
    public static EchoCameraRig Instance { get; private set; }

    private static readonly Vector3 BasePosition = new Vector3(-2.85f, 25.2f, -6.2f);
    private static readonly Vector3 LookTarget = new Vector3(-2.75f, 0.1f, -0.35f);

    private float _shake;
    private float _chromaSpike;
    private ChromaticAberration _chroma;
    private Bloom _bloom;
    private float _baseBloom = 1.35f;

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
            cam.backgroundColor = new Color(0.014f, 0.020f, 0.038f);
            transform.position = BasePosition;
            transform.LookAt(LookTarget);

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
        _bloom.threshold.Override(0.85f);
        _bloom.intensity.Override(_baseBloom);
        _bloom.scatter.Override(0.70f);
        _bloom.highQualityFiltering.Override(true);

        var tonemap = profile.Add<Tonemapping>(true);
        tonemap.mode.Override(TonemappingMode.ACES);

        var vignette = profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.01f, 0.02f, 0.05f));
        vignette.intensity.Override(0.32f);
        vignette.smoothness.Override(0.45f);

        _chroma = profile.Add<ChromaticAberration>(true);
        _chroma.intensity.Override(0.05f);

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

        transform.position = BasePosition + offset;
        transform.LookAt(LookTarget + offset * 0.35f);

        if (_chroma != null)
            _chroma.intensity.Override(0.05f + _chromaSpike);
        if (_bloom != null)
            _bloom.intensity.Override(_baseBloom + _chromaSpike * 0.85f);
    }
}
