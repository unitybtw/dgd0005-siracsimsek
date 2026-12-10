using UnityEngine;
using UnityEngine.Rendering;

public class EchoVfx : MonoBehaviour
{
    public static void SpawnSparkBurst(Vector3 origin, Color color, int count = 18, float speed = 7.5f, float scale = 0.14f)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;

        var go = new GameObject("EchoSparks");
        go.transform.position = origin;

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(scale * 0.55f, scale * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(color * 2.6f, Color.white * 2.4f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.12f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = GetUnitCubeMesh();
        renderer.sharedMaterial = EchoArena.SharedParticleMaterial();

        // Brief bright HDR flash light at impact point
        var flash = go.AddComponent<EchoFlashLight>();
        flash.Init(color, 5.0f, 6.0f, 0.24f);

        ps.Play();
    }

    public static void SpawnEchoLockBeacon(Vector3 position, Color color, float duration = 1.6f)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;

        var go = new GameObject("EchoLockBeacon");
        go.transform.position = new Vector3(position.x, 0.08f, position.z);
        var beacon = go.AddComponent<EchoLockBeacon>();
        beacon.Init(color, duration);
    }

    private static Mesh _cubeMesh;
    private static Mesh GetUnitCubeMesh()
    {
        if (_cubeMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        return _cubeMesh;
    }
}

public class EchoFlashLight : MonoBehaviour
{
    private Light _light;
    private float _maxIntensity;
    private float _duration;
    private float _elapsed;

    public void Init(Color color, float intensity, float range, float duration)
    {
        _maxIntensity = intensity;
        _duration = Mathf.Max(0.05f, duration);
        _light = gameObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = color;
        _light.intensity = intensity;
        _light.range = range;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        if (_light != null) _light.intensity = Mathf.Lerp(_maxIntensity, 0f, t * t);
        if (_elapsed >= _duration) Destroy(this);
    }
}

public class EchoLockBeacon : MonoBehaviour
{
    private LineRenderer _diamond;
    private GameObject _pillarBeam;
    private Light _light;
    private Color _color;
    private float _duration;
    private float _elapsed;

    public void Init(Color color, float duration)
    {
        _color = color;
        _duration = Mathf.Max(0.2f, duration);

        // Rotating tactical target lock diamond around the pinged hunter
        _diamond = gameObject.AddComponent<LineRenderer>();
        _diamond.loop = true;
        _diamond.useWorldSpace = false;
        _diamond.positionCount = 4;
        _diamond.startWidth = 0.09f;
        _diamond.endWidth = 0.09f;
        _diamond.sharedMaterial = EchoArena.SharedUnlitMaterial();
        SetDiamondRadius(1.05f, 1f);

        // Soft vertical holographic sonar pillar
        _pillarBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _pillarBeam.name = "HologramBeam";
        _pillarBeam.transform.SetParent(transform, false);
        _pillarBeam.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        _pillarBeam.transform.localScale = new Vector3(0.24f, 1.3f, 0.24f);
        var col = _pillarBeam.GetComponent<Collider>();
        if (col != null) Destroy(col);
        EchoArena.PaintHdr(_pillarBeam, color, 2.2f);

        _light = gameObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = color;
        _light.range = 5.5f;
        _light.intensity = 3.2f;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        float alpha = 1f - t;

        transform.Rotate(0f, 95f * Time.deltaTime, 0f);
        float radius = Mathf.Lerp(1.25f, 0.72f, Mathf.Sin(t * Mathf.PI * 0.5f));
        SetDiamondRadius(radius, alpha);

        if (_pillarBeam != null)
        {
            float beamScale = Mathf.Lerp(0.28f, 0.02f, t);
            _pillarBeam.transform.localScale = new Vector3(beamScale, Mathf.Lerp(1.4f, 0.2f, t), beamScale);
            EchoArena.PaintHdr(_pillarBeam, _color, 2.4f * alpha);
        }

        if (_light != null)
            _light.intensity = 3.2f * alpha;

        if (_elapsed >= _duration)
            Destroy(gameObject);
    }

    private void SetDiamondRadius(float r, float alpha)
    {
        Color hdr = _color * (2.6f * alpha);
        hdr.a = alpha;
        _diamond.startColor = hdr;
        _diamond.endColor = hdr;
        _diamond.SetPosition(0, new Vector3(0f, 0.1f, r));
        _diamond.SetPosition(1, new Vector3(r, 0.1f, 0f));
        _diamond.SetPosition(2, new Vector3(0f, 0.1f, -r));
        _diamond.SetPosition(3, new Vector3(-r, 0.1f, 0f));
    }
}
