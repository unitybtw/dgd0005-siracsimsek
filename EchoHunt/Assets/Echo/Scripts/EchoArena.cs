using System.Collections.Generic;
using UnityEngine;

public class EchoArena : MonoBehaviour
{
    public static EchoArena Instance { get; private set; }
    private static Material _unlitMat;
    private static MaterialPropertyBlock _props;

    private readonly List<PillarVisual> _pillarVisuals = new List<PillarVisual>();
    private static readonly Color FloorColor = new Color(0.025f, 0.032f, 0.055f);
    private static readonly Color GridColor = new Color(0.065f, 0.095f, 0.155f);
    private static readonly Color WallColor = new Color(0.14f, 0.22f, 0.34f);
    private static readonly Color PillarDimColor = new Color(0.075f, 0.105f, 0.165f);

    private class PillarVisual
    {
        public GameObject Go;
        public Vector3 Center;
        public Color HighlightColor;
        public float HighlightTimer;
    }

    private void Awake()
    {
        Instance = this;
        BuildArena();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        for (int i = 0; i < _pillarVisuals.Count; i++)
        {
            var pv = _pillarVisuals[i];
            if (pv.HighlightTimer <= 0f) continue;
            pv.HighlightTimer = Mathf.Max(0f, pv.HighlightTimer - Time.deltaTime);
            float t = Mathf.Clamp01(pv.HighlightTimer / 0.85f);
            Paint(pv.Go, Color.Lerp(PillarDimColor, pv.HighlightColor, t));
        }
    }

    public void PulsePillarsNear(Vector3 origin, float radius, Color color)
    {
        for (int i = 0; i < _pillarVisuals.Count; i++)
        {
            var pv = _pillarVisuals[i];
            float dist = Vector2.Distance(new Vector2(origin.x, origin.z), new Vector2(pv.Center.x, pv.Center.z));
            if (Mathf.Abs(dist - radius) < 1.35f)
            {
                pv.HighlightColor = color;
                pv.HighlightTimer = 0.85f;
                Paint(pv.Go, color);
            }
        }
    }

    private void BuildArena()
    {
        float w = EchoMode.ArenaHalfW * 2f;
        float h = EchoMode.ArenaHalfH * 2f;
        MakeBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.2f, h), FloorColor);

        // Subtle neon tactical grid lines on the dark floor
        for (int x = -8; x <= 8; x += 2)
            MakeBox($"GridX_{x}", new Vector3(x, 0.005f, 0f), new Vector3(0.04f, 0.01f, h), GridColor);
        for (int z = -6; z <= 6; z += 2)
            MakeBox($"GridZ_{z}", new Vector3(0f, 0.005f, z), new Vector3(w, 0.01f, 0.04f), GridColor);

        // Perimeter walls
        MakeBox("Wall_Top",    new Vector3(0f, 0.45f,  EchoMode.ArenaHalfH + 0.25f), new Vector3(w + 1f, 0.9f, 0.5f), WallColor);
        MakeBox("Wall_Bottom", new Vector3(0f, 0.45f, -EchoMode.ArenaHalfH - 0.25f), new Vector3(w + 1f, 0.9f, 0.5f), WallColor);
        MakeBox("Wall_Left",   new Vector3(-EchoMode.ArenaHalfW - 0.25f, 0.45f, 0f), new Vector3(0.5f, 0.9f, h), WallColor);
        MakeBox("Wall_Right",  new Vector3( EchoMode.ArenaHalfW + 0.25f, 0.45f, 0f), new Vector3(0.5f, 0.9f, h), WallColor);

        // Cover pillars (flash brightly when struck by a sonar wave)
        for (int i = 0; i < EchoMode.Pillars.Length; i++)
        {
            Vector4 p = EchoMode.Pillars[i];
            Vector3 center = new Vector3(p.x, 0.55f, p.y);
            GameObject go = MakeBox($"Pillar_{i}", center, new Vector3(p.z * 2f, 1.1f, p.w * 2f), PillarDimColor);
            _pillarVisuals.Add(new PillarVisual { Go = go, Center = center });
        }
    }

    private GameObject MakeBox(string name, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Paint(go, color);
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

    public static void Paint(GameObject go, Color color)
    {
        if (go == null) return;
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;
        r.sharedMaterial = SharedUnlitMaterial();
        if (_props == null) _props = new MaterialPropertyBlock();
        _props.Clear();
        _props.SetColor("_BaseColor", color);
        _props.SetColor("_Color", color);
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
                    // Inside pillar center fallback: push out along nearest axis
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
