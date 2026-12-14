using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class EchoArena : MonoBehaviour
{
    public static EchoArena Instance { get; private set; }

    [Header("Menu 3D Diorama Models (Wired by EchoSetup)")]
    public GameObject MenuCyanPrefab;
    public GameObject MenuAmberPrefab;

    private static Material _unlitMat;
    private static Material _litMat;
    private static Material _particleMat;
    private static MaterialPropertyBlock _props;

    private readonly List<PillarVisual> _pillarVisuals = new List<PillarVisual>();
    private readonly List<GameObject> _cornerBeacons = new List<GameObject>();

    private GameObject _menuDioramaRoot;
    private Transform _dioramaCyan;
    private Transform _dioramaAmber;
    private Transform _dioramaCyanRing;
    private Transform _dioramaAmberRing;

    // Brutalist Carbon-Obsidian Acoustic Chamber Palette (zero generic neon-blue glare)
    private static readonly Color WallDarkColor = new Color(0.055f, 0.064f, 0.074f);
    private static readonly Color WallTrimColor = new Color(0.24f, 0.30f, 0.34f);
    private static readonly Color PillarBodyColor = new Color(0.070f, 0.080f, 0.092f);
    private static readonly Color PillarBaseColor = new Color(0.042f, 0.048f, 0.056f);
    private static readonly Color PillarTrimIdle = new Color(0.21f, 0.25f, 0.29f);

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
        BuildMenuDiorama();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void SetupLighting()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.075f, 0.084f, 0.095f);
        RenderSettings.fog = false;

        // Crisp cool architectural titanium rim light so beveled brutalist concrete & Blender crafts catch sharp specular edges
        var dirGo = new GameObject("RimLight");
        dirGo.transform.SetParent(transform, false);
        dirGo.transform.rotation = Quaternion.Euler(54f, -32f, 0f);
        var light = dirGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.76f, 0.82f, 0.88f);
        light.intensity = 0.72f;
        light.shadows = LightShadows.None;
    }

    private void Update()
    {
        UpdateMenuDiorama();
        if (_pillarVisuals.Count == 0) return;

        for (int i = 0; i < _pillarVisuals.Count; i++)
        {
            var pv = _pillarVisuals[i];
            if (pv.HighlightTimer <= 0f) continue;
            pv.HighlightTimer = Mathf.Max(0f, pv.HighlightTimer - Time.deltaTime);
            float t = Mathf.Clamp01(pv.HighlightTimer / 1.15f);
            float smooth = t * t;
            PaintLit(pv.Body, Color.Lerp(PillarBodyColor, pv.HighlightColor * 0.35f, smooth), 0.48f, 0.68f);
            Color trimCol = Color.Lerp(PillarTrimIdle, pv.HighlightColor, smooth);
            float hdr = Mathf.Lerp(0.90f, 2.75f, smooth);
            for (int j = 0; j < pv.Trims.Count; j++)
                PaintHdr(pv.Trims[j], trimCol, hdr);
        }

        // Subtle calm architectural breathing on the 4 corner pylons
        float beaconGlow = 0.95f + 0.35f * Mathf.Sin(Time.time * 1.8f);
        for (int i = 0; i < _cornerBeacons.Count; i++)
            PaintHdr(_cornerBeacons[i], WallTrimColor, beaconGlow);
    }

    private void BuildMenuDiorama()
    {
        if (MenuCyanPrefab == null && MenuAmberPrefab == null) return;
        _menuDioramaRoot = new GameObject("MenuHunterDiorama");
        _menuDioramaRoot.transform.SetParent(transform, false);

        if (MenuCyanPrefab != null)
        {
            _dioramaCyan = SpawnDioramaCraft(MenuCyanPrefab, "ShowcaseCyan", new Vector3(-2.4f, 0.95f, 1.0f), 118f, 0, out _dioramaCyanRing);
        }
        if (MenuAmberPrefab != null)
        {
            _dioramaAmber = SpawnDioramaCraft(MenuAmberPrefab, "ShowcaseAmber", new Vector3(3.1f, 0.95f, -0.9f), -62f, 1, out _dioramaAmberRing);
        }
        _menuDioramaRoot.SetActive(EchoHud.IsOnMainMenu);
    }

    private Transform SpawnDioramaCraft(GameObject fbx, string name, Vector3 pos, float yawDeg, int side, out Transform ringOut)
    {
        ringOut = null;
        var root = new GameObject(name).transform;
        root.SetParent(_menuDioramaRoot.transform, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        var model = Instantiate(fbx, root, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        model.transform.localScale = Vector3.one * 2.15f;

        Color c = EchoMode.ColorForSide(side);
        Color hull = new Color(0.15f, 0.19f, 0.25f);
        Color trim = Color.Lerp(new Color(0.25f, 0.30f, 0.36f), c, 0.32f);
        Color core = Color.Lerp(c, Color.white, 0.22f);

        foreach (var col in model.GetComponentsInChildren<Collider>(true))
            Destroy(col);
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            if (n.Contains("RingSpinner"))
            {
                ringOut = r.transform;
                PaintHdr(r.gameObject, c, 1.45f);
            }
            else if (n.Contains("CoreOrb") || n.Contains("Visor") || n.Contains("MuzzleGlow"))
            {
                PaintHdr(r.gameObject, core, 1.85f);
            }
            else if (n.Contains("Glow"))
            {
                PaintHdr(r.gameObject, c, 1.35f);
            }
            else if (n.Contains("Spine") || n.Contains("Wing") || n.Contains("Fin") || n.Contains("Barrel") || n.Contains("Cannon"))
            {
                PaintLit(r.gameObject, trim, 0.72f, 0.84f);
            }
            else
            {
                PaintLit(r.gameObject, hull, 0.74f, 0.80f);
            }
        }

        var lightGo = new GameObject("ShowcaseLight");
        lightGo.transform.SetParent(root, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = c;
        lt.range = 7.5f;
        lt.intensity = 3.2f;

        return root;
    }

    private void UpdateMenuDiorama()
    {
        if (_menuDioramaRoot == null) return;
        bool show = EchoHud.IsOnMainMenu;
        if (_menuDioramaRoot.activeSelf != show)
            _menuDioramaRoot.SetActive(show);
        if (!show) return;

        float t = Time.unscaledTime;
        if (_dioramaCyan != null)
        {
            _dioramaCyan.localPosition = new Vector3(-2.3f + Mathf.Sin(t * 0.45f) * 0.35f, 1.05f + Mathf.Sin(t * 1.9f) * 0.10f, 1.15f + Mathf.Cos(t * 0.38f) * 0.25f);
            _dioramaCyan.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 3.5f, 118f + Mathf.Sin(t * 0.32f) * 14f, Mathf.Cos(t * 0.9f) * 3f);
        }
        if (_dioramaAmber != null)
        {
            _dioramaAmber.localPosition = new Vector3(3.2f + Mathf.Cos(t * 0.42f) * 0.35f, 1.05f + Mathf.Cos(t * 1.7f) * 0.10f, -0.95f + Mathf.Sin(t * 0.36f) * 0.25f);
            _dioramaAmber.localRotation = Quaternion.Euler(Mathf.Cos(t * 1.0f) * 3.5f, -62f + Mathf.Cos(t * 0.28f) * 14f, Mathf.Sin(t * 0.85f) * 3f);
        }
        if (_dioramaCyanRing != null) _dioramaCyanRing.Rotate(0f, 75f * Time.unscaledDeltaTime, 0f, Space.Self);
        if (_dioramaAmberRing != null) _dioramaAmberRing.Rotate(0f, -65f * Time.unscaledDeltaTime, 0f, Space.Self);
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

        // Subtle engraved center hydrographic ring & spawn pads
        BuildFloorRing("CenterRadarRing", Vector3.zero, 2.15f, 0.032f, new Color(0.24f, 0.30f, 0.34f), 1.0f);
        BuildFloorRing("SpawnDock_Cyan", new Vector3(-8.2f, 0f, 0f), 0.88f, 0.038f, EchoMode.ColorForSide(0), 1.15f);
        BuildFloorRing("SpawnDock_Amber", new Vector3(8.2f, 0f, 0f), 0.88f, 0.038f, EchoMode.ColorForSide(1), 1.15f);

        // 2. Heavy 3D perimeter walls with subtle architectural slate trim
        MakeLitBox("Wall_Top",    new Vector3(0f, 0.52f,  EchoMode.ArenaHalfH + 0.32f), new Vector3(w + 1.28f, 1.05f, 0.64f), WallDarkColor, 0.50f, 0.55f);
        MakeLitBox("Wall_Bottom", new Vector3(0f, 0.52f, -EchoMode.ArenaHalfH - 0.32f), new Vector3(w + 1.28f, 1.05f, 0.64f), WallDarkColor, 0.50f, 0.55f);
        MakeLitBox("Wall_Left",   new Vector3(-EchoMode.ArenaHalfW - 0.32f, 0.52f, 0f), new Vector3(0.64f, 1.05f, h), WallDarkColor, 0.50f, 0.55f);
        MakeLitBox("Wall_Right",  new Vector3( EchoMode.ArenaHalfW + 0.32f, 0.52f, 0f), new Vector3(0.64f, 1.05f, h), WallDarkColor, 0.50f, 0.55f);

        // Razor-thin architectural edge trim (no glowing neon laser-tag borders!)
        MakeHdrBox("Trim_Top",    new Vector3(0f, 1.05f,  EchoMode.ArenaHalfH + 0.04f), new Vector3(w + 0.16f, 0.045f, 0.055f), WallTrimColor, 1.05f);
        MakeHdrBox("Trim_Bottom", new Vector3(0f, 1.05f, -EchoMode.ArenaHalfH - 0.04f), new Vector3(w + 0.16f, 0.045f, 0.055f), WallTrimColor, 1.05f);
        MakeHdrBox("Trim_Left",   new Vector3(-EchoMode.ArenaHalfW - 0.04f, 1.05f, 0f), new Vector3(0.055f, 0.045f, h + 0.16f), WallTrimColor, 1.05f);
        MakeHdrBox("Trim_Right",  new Vector3( EchoMode.ArenaHalfW + 0.04f, 1.05f, 0f), new Vector3(0.055f, 0.045f, h + 0.16f), WallTrimColor, 1.05f);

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
            MakeLitBox($"CornerPylon_{i}", new Vector3(corners[i].x, 0.72f, corners[i].y), new Vector3(0.95f, 1.44f, 0.95f), PillarBaseColor, 0.55f, 0.65f);
            var cap = MakeHdrBox($"CornerCap_{i}", new Vector3(corners[i].x, 1.48f, corners[i].y), new Vector3(0.45f, 0.05f, 0.45f), WallTrimColor, 1.05f);
            _cornerBeacons.Add(cap);
        }

        // 3. Brutalist 3D cover monoliths (subtle dark edge when idle; blazes with sonar wave reflections on ping!)
        for (int i = 0; i < EchoMode.Pillars.Length; i++)
        {
            Vector4 p = EchoMode.Pillars[i];
            float pw = p.z * 2f;
            float ph = p.w * 2f;
            Vector3 center = new Vector3(p.x, 0.62f, p.y);

            MakeLitBox($"PillarPlinth_{i}", new Vector3(p.x, 0.08f, p.y), new Vector3(pw + 0.16f, 0.16f, ph + 0.16f), PillarBaseColor, 0.50f, 0.55f);
            GameObject body = MakeLitBox($"Pillar_{i}", center, new Vector3(pw, 1.24f, ph), PillarBodyColor, 0.48f, 0.68f);

            var pv = new PillarVisual { Body = body, Center = center };
            float topY = 1.26f;
            float tThick = 0.048f;
            pv.Trims.Add(MakeHdrBox($"PillarTrimN_{i}", new Vector3(p.x, topY, p.y + p.w - 0.025f), new Vector3(pw, 0.04f, tThick), PillarTrimIdle, 0.90f));
            pv.Trims.Add(MakeHdrBox($"PillarTrimS_{i}", new Vector3(p.x, topY, p.y - p.w + 0.025f), new Vector3(pw, 0.04f, tThick), PillarTrimIdle, 0.90f));
            pv.Trims.Add(MakeHdrBox($"PillarTrimE_{i}", new Vector3(p.x + p.z - 0.025f, topY, p.y), new Vector3(tThick, 0.04f, ph), PillarTrimIdle, 0.90f));
            pv.Trims.Add(MakeHdrBox($"PillarTrimW_{i}", new Vector3(p.x - p.z + 0.025f, topY, p.y), new Vector3(tThick, 0.04f, ph), PillarTrimIdle, 0.90f));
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
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.62f, 0.68f, 0.22f), new Color(0.28f, 0.72f, 0.66f, 0.12f));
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
        Color bg = new Color(0.036f, 0.042f, 0.048f);
        Color gridMinor = new Color(0.058f, 0.068f, 0.078f);
        Color gridMajor = new Color(0.090f, 0.105f, 0.120f);
        Color radarRing = new Color(0.145f, 0.180f, 0.205f);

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
