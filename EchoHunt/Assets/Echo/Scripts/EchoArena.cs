using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class EchoArena : MonoBehaviour
{
    public static EchoArena Instance { get; private set; }

    private static Material _unlitMat;
    private static Material _litMat;
    private static Material _particleMat;
    private static MaterialPropertyBlock _props;

    private readonly List<PillarVisual> _pillarVisuals = new List<PillarVisual>();
    private readonly List<GameObject> _cornerBeacons = new List<GameObject>();

    private static readonly Color WallDarkColor = new Color(0.055f, 0.082f, 0.135f);
    private static readonly Color WallTrimColor = new Color(0.12f, 0.45f, 0.68f);
    private static readonly Color PillarBodyColor = new Color(0.06f, 0.085f, 0.135f);
    private static readonly Color PillarBaseColor = new Color(0.035f, 0.05f, 0.085f);
    private static readonly Color PillarTrimIdle = new Color(0.11f, 0.25f, 0.42f);

    private class PillarVisual
    {
        public GameObject Body;
        public readonly List<GameObject> Trims = new List<GameObject>();
        public Vector3 Center;
        public Color HighlightColor;
        public float HighlightTimer;
    }

    private void Awake()
    {
        Instance = this;
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;

        SetupLighting();
        BuildArena();
        BuildAmbientDust();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void SetupLighting()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.06f, 0.09f, 0.15f);
        RenderSettings.fog = false;

        // Subtle cool overhead directional rim light so 3D bevels & metallic floor catch crisp highlights
        var dirGo = new GameObject("RimLight");
        dirGo.transform.SetParent(transform, false);
        dirGo.transform.rotation = Quaternion.Euler(58f, -28f, 0f);
        var light = dirGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.38f, 0.56f, 0.88f);
        light.intensity = 0.65f;
        light.shadows = LightShadows.None;
    }

    private void Update()
    {
        if (_pillarVisuals.Count == 0) return;

        for (int i = 0; i < _pillarVisuals.Count; i++)
        {
            var pv = _pillarVisuals[i];
            if (pv.HighlightTimer <= 0f) continue;
            pv.HighlightTimer = Mathf.Max(0f, pv.HighlightTimer - Time.deltaTime);
            float t = Mathf.Clamp01(pv.HighlightTimer / 1.05f);
            float smooth = t * t;
            PaintLit(pv.Body, Color.Lerp(PillarBodyColor, pv.HighlightColor * 0.45f, smooth), 0.45f, 0.65f);
            Color trimCol = Color.Lerp(PillarTrimIdle, pv.HighlightColor, smooth);
            float hdr = Mathf.Lerp(1.15f, 3.2f, smooth);
            for (int j = 0; j < pv.Trims.Count; j++)
                PaintHdr(pv.Trims[j], trimCol, hdr);
        }

        // Subtle pulse on the 4 corner radar beacons
        float beaconGlow = 1.6f + 0.8f * Mathf.Sin(Time.time * 2.4f);
        for (int i = 0; i < _cornerBeacons.Count; i++)
            PaintHdr(_cornerBeacons[i], WallTrimColor, beaconGlow);
    }

    public void PulsePillarsNear(Vector3 origin, float radius, Color color)
    {
        for (int i = 0; i < _pillarVisuals.Count; i++)
        {
            var pv = _pillarVisuals[i];
            float dist = Vector2.Distance(new Vector2(origin.x, origin.z), new Vector2(pv.Center.x, pv.Center.z));
            if (Mathf.Abs(dist - radius) < 1.55f)
            {
                pv.HighlightColor = color;
                pv.HighlightTimer = 1.05f;
                PaintLit(pv.Body, color * 0.45f, 0.45f, 0.65f);
                for (int j = 0; j < pv.Trims.Count; j++)
                    PaintHdr(pv.Trims[j], color, 3.2f);
            }
        }
    }

    private void BuildArena()
    {
        float w = EchoMode.ArenaHalfW * 2f;
        float h = EchoMode.ArenaHalfH * 2f;

        // 1. Metallic tactical sonar floor with procedural high-res hex + radar texture
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "TacticalFloor";
        floor.transform.SetParent(transform, false);
        floor.transform.position = new Vector3(0f, -0.15f, 0f);
        floor.transform.localScale = new Vector3(w + 0.6f, 0.3f, h + 0.6f);
        Destroy(floor.GetComponent<Collider>());

        var floorMat = new Material(SharedLitMaterial());
        floorMat.mainTexture = GenerateTacticalFloorTexture(1024, 720);
        floorMat.SetColor("_BaseColor", Color.white);
        floorMat.SetFloat("_Metallic", 0.38f);
        floorMat.SetFloat("_Smoothness", 0.72f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // Subtle glowing center arena radar ring (diegetic landmark)
        BuildFloorRing("CenterRadarRing", Vector3.zero, 2.15f, 0.045f, new Color(0.14f, 0.34f, 0.56f), 1.35f);
        BuildFloorRing("SpawnDock_Cyan", new Vector3(-8.2f, 0f, 0f), 0.92f, 0.055f, EchoMode.ColorForSide(0), 1.85f);
        BuildFloorRing("SpawnDock_Amber", new Vector3(8.2f, 0f, 0f), 0.92f, 0.055f, EchoMode.ColorForSide(1), 1.85f);

        // 2. Heavy 3D perimeter walls with inner glowing HDR laser trim
        MakeLitBox("Wall_Top",    new Vector3(0f, 0.52f,  EchoMode.ArenaHalfH + 0.32f), new Vector3(w + 1.28f, 1.05f, 0.64f), WallDarkColor, 0.55f, 0.6f);
        MakeLitBox("Wall_Bottom", new Vector3(0f, 0.52f, -EchoMode.ArenaHalfH - 0.32f), new Vector3(w + 1.28f, 1.05f, 0.64f), WallDarkColor, 0.55f, 0.6f);
        MakeLitBox("Wall_Left",   new Vector3(-EchoMode.ArenaHalfW - 0.32f, 0.52f, 0f), new Vector3(0.64f, 1.05f, h), WallDarkColor, 0.55f, 0.6f);
        MakeLitBox("Wall_Right",  new Vector3( EchoMode.ArenaHalfW + 0.32f, 0.52f, 0f), new Vector3(0.64f, 1.05f, h), WallDarkColor, 0.55f, 0.6f);

        // Inner neon barrier trims
        MakeHdrBox("Trim_Top",    new Vector3(0f, 1.05f,  EchoMode.ArenaHalfH + 0.04f), new Vector3(w + 0.16f, 0.06f, 0.08f), WallTrimColor, 1.75f);
        MakeHdrBox("Trim_Bottom", new Vector3(0f, 1.05f, -EchoMode.ArenaHalfH - 0.04f), new Vector3(w + 0.16f, 0.06f, 0.08f), WallTrimColor, 1.75f);
        MakeHdrBox("Trim_Left",   new Vector3(-EchoMode.ArenaHalfW - 0.04f, 1.05f, 0f), new Vector3(0.08f, 0.06f, h + 0.16f), WallTrimColor, 1.75f);
        MakeHdrBox("Trim_Right",  new Vector3( EchoMode.ArenaHalfW + 0.04f, 1.05f, 0f), new Vector3(0.08f, 0.06f, h + 0.16f), WallTrimColor, 1.75f);

        // 4 Corner tactical pylons
        Vector2[] corners =
        {
            new Vector2(-EchoMode.ArenaHalfW - 0.35f,  EchoMode.ArenaHalfH + 0.35f),
            new Vector2( EchoMode.ArenaHalfW + 0.35f,  EchoMode.ArenaHalfH + 0.35f),
            new Vector2(-EchoMode.ArenaHalfW - 0.35f, -EchoMode.ArenaHalfH - 0.35f),
            new Vector2( EchoMode.ArenaHalfW + 0.35f, -EchoMode.ArenaHalfH - 0.35f),
        };
        for (int i = 0; i < corners.Length; i++)
        {
            MakeLitBox($"CornerPylon_{i}", new Vector3(corners[i].x, 0.72f, corners[i].y), new Vector3(0.95f, 1.44f, 0.95f), PillarBaseColor, 0.6f, 0.7f);
            var cap = MakeHdrBox($"CornerCap_{i}", new Vector3(corners[i].x, 1.48f, corners[i].y), new Vector3(0.55f, 0.08f, 0.55f), WallTrimColor, 2.0f);
            _cornerBeacons.Add(cap);
        }

        // 3. Architectural 3D cover pillars (plinth + metallic core + 4 glowing HDR top-edge frame strips)
        for (int i = 0; i < EchoMode.Pillars.Length; i++)
        {
            Vector4 p = EchoMode.Pillars[i];
            float pw = p.z * 2f;
            float ph = p.w * 2f;
            Vector3 center = new Vector3(p.x, 0.62f, p.y);

            MakeLitBox($"PillarPlinth_{i}", new Vector3(p.x, 0.08f, p.y), new Vector3(pw + 0.14f, 0.16f, ph + 0.14f), PillarBaseColor, 0.5f, 0.55f);
            GameObject body = MakeLitBox($"Pillar_{i}", center, new Vector3(pw, 1.24f, ph), PillarBodyColor, 0.45f, 0.65f);

            var pv = new PillarVisual { Body = body, Center = center };
            float topY = 1.26f;
            float tThick = 0.08f;
            pv.Trims.Add(MakeHdrBox($"PillarTrimN_{i}", new Vector3(p.x, topY, p.y + p.w - 0.04f), new Vector3(pw, 0.055f, tThick), PillarTrimIdle, 1.15f));
            pv.Trims.Add(MakeHdrBox($"PillarTrimS_{i}", new Vector3(p.x, topY, p.y - p.w + 0.04f), new Vector3(pw, 0.055f, tThick), PillarTrimIdle, 1.15f));
            pv.Trims.Add(MakeHdrBox($"PillarTrimE_{i}", new Vector3(p.x + p.z - 0.04f, topY, p.y), new Vector3(tThick, 0.055f, ph), PillarTrimIdle, 1.15f));
            pv.Trims.Add(MakeHdrBox($"PillarTrimW_{i}", new Vector3(p.x - p.z + 0.04f, topY, p.y), new Vector3(tThick, 0.055f, ph), PillarTrimIdle, 1.15f));
            _pillarVisuals.Add(pv);
        }
    }

    private void BuildFloorRing(string name, Vector3 center, float radius, float width, Color color, float hdr)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(center.x, 0.02f, center.z);
        var lr = go.AddComponent<LineRenderer>();
        lr.loop = true;
        lr.useWorldSpace = false;
        const int segs = 48;
        lr.positionCount = segs;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.sharedMaterial = SharedParticleMaterial();
        Color c = color * hdr;
        c.a = 0.85f;
        lr.startColor = c;
        lr.endColor = c;
        for (int i = 0; i < segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }

    private void BuildAmbientDust()
    {
        var go = new GameObject("AmbientRadarMotes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, 1.4f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.maxParticles = 45;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.65f, 0.95f, 0.32f), new Color(0.45f, 0.78f, 1f, 0.16f));
        main.prewarm = true;

        var emission = ps.emission;
        emission.rateOverTime = 7f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(EchoMode.ArenaHalfW * 1.9f, 2.2f, EchoMode.ArenaHalfH * 1.9f);

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = SharedParticleMaterial();
        ps.Play();
    }

    private static Texture2D GenerateTacticalFloorTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.anisoLevel = 8;

        Color32[] pixels = new Color32[width * height];
        Color bg = new Color(0.022f, 0.032f, 0.056f);
        Color gridMinor = new Color(0.048f, 0.075f, 0.125f);
        Color gridMajor = new Color(0.075f, 0.135f, 0.225f);
        Color radarRing = new Color(0.095f, 0.195f, 0.315f);

        float cx = width * 0.5f;
        float cy = height * 0.5f;
        float pxPerUnitX = width / (EchoMode.ArenaHalfW * 2f);
        float pxPerUnitY = height / (EchoMode.ArenaHalfH * 2f);

        for (int y = 0; y < height; y++)
        {
            float wy = (y - cy) / pxPerUnitY;
            for (int x = 0; x < width; x++)
            {
                float wx = (x - cx) / pxPerUnitX;
                float dist = Mathf.Sqrt(wx * wx + wy * wy);

                // Subtle radial vignette baked into floor plate
                float radFade = Mathf.Clamp01(1f - dist * 0.045f);
                Color c = Color.Lerp(bg * 0.75f, bg * 1.18f, radFade);

                // Fine 1-unit tactical grid & 2-unit major grid
                float gx1 = Mathf.Abs(wx - Mathf.Round(wx));
                float gy1 = Mathf.Abs(wy - Mathf.Round(wy));
                if (gx1 < 0.024f || gy1 < 0.024f)
                    c = Color.Lerp(c, gridMinor, 0.65f);

                float gx2 = Mathf.Abs((wx * 0.5f) - Mathf.Round(wx * 0.5f));
                float gy2 = Mathf.Abs((wy * 0.5f) - Mathf.Round(wy * 0.5f));
                if (gx2 < 0.016f || gy2 < 0.016f)
                    c = Color.Lerp(c, gridMajor, 0.78f);

                // Crosshair ticks at grid intersections
                if (gx2 < 0.045f && gy2 < 0.045f && (gx2 < 0.014f || gy2 < 0.014f))
                    c = Color.Lerp(c, radarRing, 0.85f);

                // Concentric sonar range rings at r = 4.0 and r = 8.0
                if (Mathf.Abs(dist - 4.0f) < 0.032f || Mathf.Abs(dist - 8.0f) < 0.032f)
                    c = Color.Lerp(c, radarRing, 0.55f);

                // Center dividing stealth meridian line
                if (Mathf.Abs(wx) < 0.035f)
                    c = Color.Lerp(c, radarRing, 0.6f);

                pixels[y * width + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private GameObject MakeLitBox(string name, Vector3 pos, Vector3 scale, Color color, float metallic, float smoothness)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        PaintLit(go, color, metallic, smoothness);
        return go;
    }

    private GameObject MakeHdrBox(string name, Vector3 pos, Vector3 scale, Color color, float hdrIntensity)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        PaintHdr(go, color, hdrIntensity);
        return go;
    }

    public static Material SharedUnlitMaterial()
    {
        if (_unlitMat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _unlitMat = new Material(shader);
        }
        return _unlitMat;
    }

    public static Material SharedLitMaterial()
    {
        if (_litMat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Universal Render Pipeline/Unlit");
            _litMat = new Material(shader);
        }
        return _litMat;
    }

    public static Material SharedParticleMaterial()
    {
        if (_particleMat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Sprites/Default")
                      ?? Shader.Find("Universal Render Pipeline/Unlit");
            _particleMat = new Material(shader);
            _particleMat.SetColor("_BaseColor", Color.white);
            _particleMat.SetColor("_Color", Color.white);
        }
        return _particleMat;
    }

    public static void Paint(GameObject go, Color color) => PaintHdr(go, color, 1.0f);

    public static void PaintHdr(GameObject go, Color color, float hdrIntensity)
    {
        if (go == null) return;
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;
        r.sharedMaterial = SharedUnlitMaterial();
        if (_props == null) _props = new MaterialPropertyBlock();
        _props.Clear();
        Color hdr = new Color(color.r * hdrIntensity, color.g * hdrIntensity, color.b * hdrIntensity, color.a);
        _props.SetColor("_BaseColor", hdr);
        _props.SetColor("_Color", hdr);
        r.SetPropertyBlock(_props);
    }

    public static void PaintLit(GameObject go, Color color, float metallic = 0.4f, float smoothness = 0.65f)
    {
        if (go == null) return;
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;
        r.sharedMaterial = SharedLitMaterial();
        if (_props == null) _props = new MaterialPropertyBlock();
        _props.Clear();
        _props.SetColor("_BaseColor", color);
        _props.SetColor("_Color", color);
        _props.SetFloat("_Metallic", metallic);
        _props.SetFloat("_Smoothness", smoothness);
        r.SetPropertyBlock(_props);
    }

    public static Vector3 ResolveCircleWallsAndPillars(Vector3 pos, float radius)
    {
        float xLim = EchoMode.ArenaHalfW - radius;
        float zLim = EchoMode.ArenaHalfH - radius;
        pos.x = Mathf.Clamp(pos.x, -xLim, xLim);
        pos.z = Mathf.Clamp(pos.z, -zLim, zLim);

        for (int i = 0; i < EchoMode.Pillars.Length; i++)
        {
            Vector4 p = EchoMode.Pillars[i];
            float closestX = Mathf.Clamp(pos.x, p.x - p.z, p.x + p.z);
            float closestZ = Mathf.Clamp(pos.z, p.y - p.w, p.y + p.w);
            float dx = pos.x - closestX;
            float dz = pos.z - closestZ;
            float distSq = dx * dx + dz * dz;
            if (distSq < radius * radius)
            {
                if (distSq > 0.00001f)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float push = radius - dist;
                    pos.x += (dx / dist) * push;
                    pos.z += (dz / dist) * push;
                }
                else
                {
                    float penX = (p.z + radius) - Mathf.Abs(pos.x - p.x);
                    float penZ = (p.w + radius) - Mathf.Abs(pos.z - p.y);
                    if (penX < penZ) pos.x = p.x + (pos.x >= p.x ? p.z + radius : -(p.z + radius));
                    else pos.z = p.y + (pos.z >= p.y ? p.w + radius : -(p.w + radius));
                }
            }
        }
        return pos;
    }

    public static bool HitsWallOrPillar(Vector3 pos, float radius)
    {
        if (Mathf.Abs(pos.x) > EchoMode.ArenaHalfW - radius || Mathf.Abs(pos.z) > EchoMode.ArenaHalfH - radius)
            return true;
        for (int i = 0; i < EchoMode.Pillars.Length; i++)
        {
            Vector4 p = EchoMode.Pillars[i];
            float closestX = Mathf.Clamp(pos.x, p.x - p.z, p.x + p.z);
            float closestZ = Mathf.Clamp(pos.z, p.y - p.w, p.y + p.w);
            float dx = pos.x - closestX;
            float dz = pos.z - closestZ;
            if (dx * dx + dz * dz < radius * radius) return true;
        }
        return false;
    }
}
