using UnityEngine;

public class EchoSonarRing : MonoBehaviour
{
    private LineRenderer _line;
    private Color _baseColor;
    private float _elapsed;
    private float _duration;
    private float _startRadius;
    private float _endRadius;
    private bool _pulsePillars;
    private const int Segments = 64;

    public static void Spawn(Vector3 origin, Color color, float startRadius, float endRadius, float duration, bool pulsePillars)
    {
        var go = new GameObject("SonarRing");
        go.transform.position = new Vector3(origin.x, 0.12f, origin.z);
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

        _line = gameObject.AddComponent<LineRenderer>();
        _line.loop = true;
        _line.useWorldSpace = false;
        _line.positionCount = Segments;
        _line.startWidth = 0.12f;
        _line.endWidth = 0.12f;
        _line.sharedMaterial = EchoArena.SharedUnlitMaterial();
        _line.startColor = color;
        _line.endColor = color;
        DrawCircle(startRadius, 1f);
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float radius = Mathf.Lerp(_startRadius, _endRadius, 1f - Mathf.Pow(1f - t, 2f));
        float alpha = 1f - t;
        DrawCircle(radius, alpha);
        if (_pulsePillars && EchoArena.Instance != null)
            EchoArena.Instance.PulsePillarsNear(transform.position, radius, _baseColor * 0.85f);
        if (_elapsed >= _duration)
            Destroy(gameObject);
    }

    private void DrawCircle(float radius, float alpha)
    {
        Color c = _baseColor * Mathf.Clamp01(alpha * 1.1f);
        c.a = alpha;
        _line.startColor = c;
        _line.endColor = c;
        _line.startWidth = Mathf.Lerp(0.16f, 0.03f, 1f - alpha);
        _line.endWidth = _line.startWidth;
        float step = Mathf.PI * 2f / Segments;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * step;
            _line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }
}
