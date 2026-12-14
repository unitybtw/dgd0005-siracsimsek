using UnityEngine;
using UnityEngine.Rendering;

public class EchoSonarRing : MonoBehaviour
{
    private LineRenderer _leadLine;
    private LineRenderer _trailLine;
    private LineRenderer _outerHaloLine;
    private Light _waveLight;
    private Color _baseColor;
    private float _elapsed;
    private float _duration;
    private float _startRadius;
    private float _endRadius;
    private bool _pulsePillars;
    private const int Segments = 72;

    public static void Spawn(Vector3 origin, Color color, float startRadius, float endRadius, float duration, bool pulsePillars)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;

        var go = new GameObject("SonarRing");
        go.transform.position = new Vector3(origin.x, 0.14f, origin.z);
        var ring = go.AddComponent<EchoSonarRing>();
        ring.Init(color, startRadius, endRadius, duration, pulsePillars);
    }

    private void Init(Color color, float startRadius, float endRadius, float duration, bool pulsePillars)
    {
        _baseColor = color;
        _startRadius = startRadius;
        _endRadius = endRadius;
        _duration = Mathf.Max(0.1f, duration);
        _pulsePillars = pulsePillars;

        _leadLine = CreateRingLine(gameObject, 0.14f);

        // Secondary resonant inner harmonic echo ring
        var trailGo = new GameObject("InnerWave");
        trailGo.transform.SetParent(transform, false);
        trailGo.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        _trailLine = CreateRingLine(trailGo, 0.07f);

        // Crisp subtle leading acoustic shockfront ahead of primary wave
        var outerGo = new GameObject("OuterWave");
        outerGo.transform.SetParent(transform, false);
        outerGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        _outerHaloLine = CreateRingLine(outerGo, 0.04f);

        // Dynamic sweeping point light that illuminates the metallic floor and cover pillars
        if (pulsePillars)
        {
            _waveLight = gameObject.AddComponent<Light>();
            _waveLight.type = LightType.Point;
            _waveLight.color = color;
            _waveLight.range = 4f;
            _waveLight.intensity = 6.2f;
        }

        DrawCircle(_leadLine, startRadius, 1f, 2.8f, 0.14f);
        DrawCircle(_trailLine, startRadius * 0.85f, 0.55f, 1.7f, 0.07f);
        DrawCircle(_outerHaloLine, startRadius * 1.06f, 0.45f, 2.2f, 0.038f);
    }

    private static LineRenderer CreateRingLine(GameObject target, float width)
    {
        var lr = target.AddComponent<LineRenderer>();
        lr.loop = true;
        lr.useWorldSpace = false;
        lr.positionCount = Segments;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sharedMaterial = EchoArena.SharedParticleMaterial();
        return lr;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float ease = 1f - Mathf.Pow(1f - t, 2.2f);
        float radius = Mathf.Lerp(_startRadius, _endRadius, ease);
        float alpha = Mathf.Pow(1f - t, 1.15f);

        DrawCircle(_leadLine, radius, alpha, 2.8f, Mathf.Lerp(0.15f, 0.028f, t));
        float innerRadius = Mathf.Max(0.1f, radius * 0.85f - 0.16f);
        DrawCircle(_trailLine, innerRadius, alpha * 0.50f, 1.8f, Mathf.Lerp(0.075f, 0.016f, t));
        DrawCircle(_outerHaloLine, radius + 0.18f, alpha * 0.42f, 2.4f, Mathf.Lerp(0.042f, 0.010f, t));

        if (_waveLight != null)
        {
            _waveLight.range = Mathf.Lerp(4.5f, _endRadius * 1.25f, ease);
            _waveLight.intensity = Mathf.Lerp(6.5f, 0f, t * t);
        }

        if (_pulsePillars && EchoArena.Instance != null)
            EchoArena.Instance.PulsePillarsNear(transform.position, radius, _baseColor);

        if (_elapsed >= _duration)
            Destroy(gameObject);
    }

    private void DrawCircle(LineRenderer lr, float radius, float alpha, float hdr, float width)
    {
        if (lr == null) return;
        Color c = new Color(_baseColor.r * hdr * alpha, _baseColor.g * hdr * alpha, _baseColor.b * hdr * alpha, alpha);
        lr.startColor = c;
        lr.endColor = c;
        lr.startWidth = width;
        lr.endWidth = width;
        float step = Mathf.PI * 2f / Segments;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * step;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }
}
