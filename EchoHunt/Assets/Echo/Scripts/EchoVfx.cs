using UnityEngine;
using UnityEngine.Rendering;

public class EchoVfx : MonoBehaviour
{
    private static bool IsHeadless => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode;

    public static void SpawnSparkBurst(Vector3 origin, Color color, int count = 18, float speed = 7.5f, float scale = 0.14f)
    {
        if (IsHeadless) return;

        var go = new GameObject("EchoSparks");
        go.transform.position = origin;

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.65f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.54f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.40f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(scale * 0.50f, scale * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(color * 2.4f, Color.white * 2.2f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.14f;

        var damp = ps.limitVelocityOverLifetime;
        damp.enabled = true;
        damp.limit = 0.4f;
        damp.dampen = 0.14f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = GetUnitCubeMesh();
        renderer.sharedMaterial = EchoArena.SharedParticleMaterial();

        var flash = go.AddComponent<EchoFlashLight>();
        flash.Init(color, 4.8f, 6.0f, 0.24f);

        ps.Play();
    }

    // Crisp directional plasma muzzle burst when a hunter fires a bolt
    public static void SpawnMuzzleFlash(Vector3 origin, Vector3 forward, Color color)
    {
        if (IsHeadless) return;

        var go = new GameObject("EchoMuzzleFlash");
        go.transform.position = origin;
        if (forward.sqrMagnitude > 0.001f)
            go.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.28f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 9.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white * 2.8f, color * 2.5f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.06f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = GetUnitCubeMesh();
        renderer.sharedMaterial = EchoArena.SharedParticleMaterial();

        var flash = go.AddComponent<EchoFlashLight>();
        flash.Init(color, 5.5f, 5.2f, 0.12f);

        ps.Play();
    }

    // Acoustic phase-shift burst when a cloaked hunter materializes into view
    public static void SpawnDecloakBurst(Vector3 position, Color color)
    {
        if (IsHeadless) return;

        var go = new GameObject("EchoDecloakBurst");
        go.transform.position = new Vector3(position.x, 0.16f, position.z);
        var fx = go.AddComponent<EchoPhaseRingFx>();
        fx.Init(color, 0.32f, 1.35f, 0.08f, 1.05f, 0.36f, rising: true);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.45f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.46f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.095f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white * 2.4f, color * 2.2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.52f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = GetUnitCubeMesh();
        renderer.sharedMaterial = EchoArena.SharedParticleMaterial();

        var flash = go.AddComponent<EchoFlashLight>();
        flash.Init(color, 4.2f, 5.2f, 0.22f);
        ps.Play();
    }

    // Dual ascending materialization rings + shield pulse on spawn/respawn
    public static void SpawnMaterializeEffect(Vector3 position, Color color)
    {
        if (IsHeadless) return;

        var g1 = new GameObject("EchoMatRingA");
        g1.transform.position = new Vector3(position.x, 0.08f, position.z);
        g1.AddComponent<EchoPhaseRingFx>().Init(Color.white, 0.95f, 0.62f, 0.06f, 1.30f, 0.55f, rising: true);

        var g2 = new GameObject("EchoMatRingB");
        g2.transform.position = new Vector3(position.x, 0.14f, position.z);
        g2.AddComponent<EchoPhaseRingFx>().Init(color, 0.25f, 1.85f, 0.14f, 0.22f, 0.48f, rising: false);

        SpawnDecloakBurst(position, color);
    }

    // Multi-stage plasma shockwave + staggered echo ring + directional shards on hit / round win
    public static void SpawnEliminationBurst(Vector3 origin, Color color, bool isRoundWin)
    {
        if (IsHeadless) return;

        // Primary white-hot expanding shockwave ring + secondary colored harmonic wave
        EchoSonarRing.Spawn(origin, Color.white, 0.18f, isRoundWin ? 6.4f : 4.2f, isRoundWin ? 0.52f : 0.36f, false);
        EchoSonarRing.Spawn(origin, color, 0.35f, isRoundWin ? 9.2f : 5.6f, isRoundWin ? 0.95f : 0.65f, true);

        // Rising plasma vortex ring
        var vortex = new GameObject("EchoElimVortex");
        vortex.transform.position = new Vector3(origin.x, 0.15f, origin.z);
        vortex.AddComponent<EchoPhaseRingFx>().Init(color, 0.35f, isRoundWin ? 2.8f : 1.9f, 0.10f, 1.75f, 0.55f, rising: true);

        // High-energy shattered debris burst
        SpawnSparkBurst(origin, color, isRoundWin ? 48 : 30, isRoundWin ? 12.0f : 9.4f, isRoundWin ? 0.17f : 0.14f);
        // Lingering slower glowing embers
        SpawnSparkBurst(origin + Vector3.up * 0.2f, Color.white, isRoundWin ? 20 : 12, 4.2f, 0.08f);
    }

    public static void SpawnEchoLockBeacon(Vector3 position, Color color, float duration = 1.6f)
    {
        if (IsHeadless) return;

        var go = new GameObject("EchoLockBeacon");
        go.transform.position = new Vector3(position.x, 0.08f, position.z);
        var beacon = go.AddComponent<EchoLockBeacon>();
        beacon.Init(color, duration);
    }

    private static Mesh _cubeMesh;
    public static Mesh GetUnitCubeMesh()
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

// Crisp animated rising/expanding phase ring used for decloak, respawn materialization, and elimination
public class EchoPhaseRingFx : MonoBehaviour
{
    private LineRenderer _lr;
    private Color _color;
    private float _rStart, _rEnd, _yStart, _yEnd, _duration, _elapsed;
    private bool _rising;
    private const int Segs = 40;

    public void Init(Color color, float rStart, float rEnd, float yStart, float yEnd, float duration, bool rising)
    {
        _color = color;
        _rStart = rStart;
        _rEnd = rEnd;
        _yStart = yStart;
        _yEnd = yEnd;
        _duration = Mathf.Max(0.08f, duration);
        _rising = rising;

        _lr = gameObject.AddComponent<LineRenderer>();
        _lr.loop = true;
        _lr.useWorldSpace = false;
        _lr.positionCount = Segs;
        _lr.sharedMaterial = EchoArena.SharedParticleMaterial();
        UpdateRing(0f);
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        UpdateRing(t);
        if (_elapsed >= _duration)
            Destroy(gameObject);
    }

    private void UpdateRing(float t)
    {
        float ease = 1f - Mathf.Pow(1f - t, 2.5f);
        float r = Mathf.Lerp(_rStart, _rEnd, ease);
        float y = _rising ? Mathf.Lerp(_yStart, _yEnd, ease) : _yStart;
        float alpha = Mathf.Pow(1f - t, 1.3f);
        float width = Mathf.Lerp(0.095f, 0.015f, t);

        Color c = new Color(_color.r * 2.4f * alpha, _color.g * 2.4f * alpha, _color.b * 2.4f * alpha, alpha);
        _lr.startColor = c;
        _lr.endColor = c;
        _lr.startWidth = width;
        _lr.endWidth = width;

        float step = Mathf.PI * 2f / Segs;
        for (int i = 0; i < Segs; i++)
        {
            float a = i * step;
            _lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
        }
    }
}

// AAA Multi-Layered Tactical Target Lock Reticle (Snapping Corner Brackets + Segmented Counter-Rotating Ring + Vertical Scan Ring + Rising Motes)
public class EchoLockBeacon : MonoBehaviour
{
    private readonly LineRenderer[] _brackets = new LineRenderer[4];
    private readonly LineRenderer[] _arcSegs = new LineRenderer[8];
    private LineRenderer _scanRing;
    private Transform _bracketRoot;
    private Transform _ringRoot;
    private Light _light;
    private Color _color;
    private float _duration;
    private float _elapsed;

    private const int ScanSegs = 40;
    private const int ArcPoints = 7;

    public void Init(Color color, float duration)
    {
        _color = color;
        _duration = Mathf.Max(0.25f, duration);

        // 1. Snapping Aerospace Corner Brackets (4 sharp L-reticles slamming inward onto target)
        _bracketRoot = new GameObject("LockBrackets").transform;
        _bracketRoot.SetParent(transform, false);
        for (int i = 0; i < 4; i++)
        {
            var bg = new GameObject($"Bracket_{i}");
            bg.transform.SetParent(_bracketRoot, false);
            var lr = bg.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.positionCount = 3;
            lr.sharedMaterial = EchoArena.SharedParticleMaterial();
            _brackets[i] = lr;
        }

        // 2. Counter-rotating 8-segment precision tactical ring
        _ringRoot = new GameObject("LockRing").transform;
        _ringRoot.SetParent(transform, false);
        for (int i = 0; i < 8; i++)
        {
            var ag = new GameObject($"Arc_{i}");
            ag.transform.SetParent(_ringRoot, false);
            var lr = ag.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.positionCount = ArcPoints;
            lr.sharedMaterial = EchoArena.SharedParticleMaterial();
            _arcSegs[i] = lr;
        }

        // 3. Vertical Holographic Scan-Ring Sweep (replaces ugly primitive cylinder!)
        var scanGo = new GameObject("HoloScanRing");
        scanGo.transform.SetParent(transform, false);
        _scanRing = scanGo.AddComponent<LineRenderer>();
        _scanRing.useWorldSpace = false;
        _scanRing.loop = true;
        _scanRing.positionCount = ScanSegs;
        _scanRing.sharedMaterial = EchoArena.SharedParticleMaterial();

        // 4. Rising holographic acoustic data motes
        var ps = gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = _duration;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.70f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
        main.startColor = new ParticleSystem.MinMaxGradient(color * 2.2f, Color.white * 2.0f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 24f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.68f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Mesh;
        pr.mesh = EchoVfx.GetUnitCubeMesh();
        pr.sharedMaterial = EchoArena.SharedParticleMaterial();
        ps.Play();

        // 5. Crisp target highlight point light
        _light = gameObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = color;
        _light.range = 5.6f;
        _light.intensity = 3.4f;

        UpdateVisuals(0f);
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / _duration);
        UpdateVisuals(t);
        if (_elapsed >= _duration)
            Destroy(gameObject);
    }

    private void UpdateVisuals(float t)
    {
        // Snappy lock-on snap-in (0 -> 0.20s) with crisp overshoot spring!
        float lockU = Mathf.Clamp01(_elapsed / 0.22f);
        float overshoot = 1f - Mathf.Pow(1f - lockU, 3f) * Mathf.Cos(lockU * Mathf.PI * 1.15f);
        float alpha = t < 0.72f ? 1f : Mathf.Clamp01((1f - t) / 0.28f);

        // Rotate brackets smoothly and counter-rotate segmented inner ring
        _bracketRoot.localRotation = Quaternion.Euler(0f, 45f + _elapsed * 32f, 0f);
        _ringRoot.localRotation = Quaternion.Euler(0f, -_elapsed * 68f, 0f);

        float bracketDist = Mathf.Lerp(2.15f, 0.86f, overshoot) + Mathf.Sin(_elapsed * 7f) * 0.03f;
        float armLen = Mathf.Lerp(0.46f, 0.30f, overshoot);
        Color bCol = Color.Lerp(Color.white, _color, Mathf.Clamp01(_elapsed / 0.25f)) * (2.5f * alpha);
        bCol.a = alpha;

        float[] sx = { 1f, -1f, -1f, 1f };
        float[] sz = { 1f, 1f, -1f, -1f };
        for (int i = 0; i < 4; i++)
        {
            var lr = _brackets[i];
            lr.startColor = bCol;
            lr.endColor = bCol;
            lr.startWidth = 0.068f;
            lr.endWidth = 0.068f;
            float cx = sx[i] * bracketDist;
            float cz = sz[i] * bracketDist;
            lr.SetPosition(0, new Vector3(cx - sx[i] * armLen, 0.14f, cz));
            lr.SetPosition(1, new Vector3(cx, 0.14f, cz));
            lr.SetPosition(2, new Vector3(cx, 0.14f, cz - sz[i] * armLen));
        }

        // Counter-rotating 8-segment inner tactical ring
        float ringR = Mathf.Lerp(1.45f, 0.74f, overshoot);
        Color rCol = _color * (1.85f * alpha);
        rCol.a = alpha * 0.85f;
        float segSpan = (Mathf.PI * 2f) / 8f;
        for (int i = 0; i < 8; i++)
        {
            var lr = _arcSegs[i];
            lr.startColor = rCol;
            lr.endColor = rCol;
            lr.startWidth = 0.038f;
            lr.endWidth = 0.038f;
            float a0 = i * segSpan + segSpan * 0.16f;
            float a1 = (i + 1) * segSpan - segSpan * 0.16f;
            for (int p = 0; p < ArcPoints; p++)
            {
                float a = Mathf.Lerp(a0, a1, p / (float)(ArcPoints - 1));
                lr.SetPosition(p, new Vector3(Mathf.Cos(a) * ringR, 0.10f, Mathf.Sin(a) * ringR));
            }
        }

        // Vertical holographic scan-ring sweeping smoothly up & down over the revealed ship
        float scanPhase = 0.5f - 0.5f * Mathf.Cos(_elapsed * Mathf.PI * 2.2f);
        float scanY = Mathf.Lerp(0.08f, 1.15f, scanPhase);
        float scanR = Mathf.Lerp(0.76f, 0.58f, scanPhase);
        Color sCol = Color.Lerp(_color, Color.white, 0.35f) * (2.2f * alpha);
        sCol.a = alpha * 0.90f;
        _scanRing.startColor = sCol;
        _scanRing.endColor = sCol;
        _scanRing.startWidth = 0.048f;
        _scanRing.endWidth = 0.048f;
        float step = Mathf.PI * 2f / ScanSegs;
        for (int i = 0; i < ScanSegs; i++)
        {
            float a = i * step;
            _scanRing.SetPosition(i, new Vector3(Mathf.Cos(a) * scanR, scanY, Mathf.Sin(a) * scanR));
        }

        if (_light != null)
            _light.intensity = Mathf.Lerp(3.8f, 0f, t * t);
    }
}
