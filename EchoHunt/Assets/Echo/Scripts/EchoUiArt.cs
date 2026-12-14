using UnityEngine;

public static class EchoUiArt
{
    private static Font _displayBold;
    private static Font _displayMedium;
    private static Font _monoBold;
    private static Font _monoMedium;

    private static Sprite _solid;
    private static Sprite _border1Px;
    private static Sprite _cornerBrackets;
    private static Sprite _topFade;
    private static Sprite _leftFade;
    private static Sprite _vignette;
    private static Sprite _radarDial;
    private static Sprite _radarSweep;
    private static Sprite _circle;
    private static Sprite _sonarIcon;
    private static Sprite _pulseIcon;

    public static void RegisterFonts(Font displayBold, Font displayMedium, Font monoBold, Font monoMedium)
    {
        if (displayBold != null) _displayBold = displayBold;
        if (displayMedium != null) _displayMedium = displayMedium;
        if (monoBold != null) _monoBold = monoBold;
        if (monoMedium != null) _monoMedium = monoMedium;
    }

    public static Font DisplayBold => _displayBold ??= FallbackFont();
    public static Font DisplayMedium => _displayMedium ??= DisplayBold;
    public static Font MonoBold => _monoBold ??= DisplayBold;
    public static Font MonoMedium => _monoMedium ??= MonoBold;

    private static Font FallbackFont()
    {
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    public static Sprite Solid => _solid ??= MakeSprite(MakeSolidTex(Color.white), Vector4.zero);
    public static Sprite Border1Px => _border1Px ??= MakeSprite(MakeRectBorderTex(64, 1), new Vector4(8, 8, 8, 8));
    public static Sprite CornerBrackets => _cornerBrackets ??= MakeSprite(MakeCornerBracketsTex(64, 10, 2), new Vector4(16, 16, 16, 16));
    public static Sprite TopFade => _topFade ??= MakeSprite(MakeVerticalFadeTex(128, true), Vector4.zero);
    public static Sprite LeftFade => _leftFade ??= MakeSprite(MakeHorizontalFadeTex(256), Vector4.zero);
    public static Sprite Vignette => _vignette ??= MakeSprite(MakeVignetteTex(256), Vector4.zero);
    public static Sprite RadarDial => _radarDial ??= MakeSprite(MakeRadarDialTex(512), Vector4.zero);
    public static Sprite RadarSweep => _radarSweep ??= MakeSprite(MakeRadarSweepTex(512), Vector4.zero);
    public static Sprite Circle => _circle ??= MakeSprite(MakeCircleTex(64), Vector4.zero);
    public static Sprite SonarIcon => _sonarIcon ??= MakeSprite(MakeSonarIconTex(128), Vector4.zero);
    public static Sprite PulseIcon => _pulseIcon ??= MakeSprite(MakePulseIconTex(128), Vector4.zero);

    private static Sprite MakeSprite(Texture2D tex, Vector4 border)
    {
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    private static Texture2D MakeSolidTex(Color c)
    {
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var cols = new Color[16];
        for (int i = 0; i < cols.Length; i++) cols[i] = c;
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    // Crisp Swiss-brutalist 1px sharp-corner rectangular border (9-sliced)
    private static Texture2D MakeRectBorderTex(int sz, int thickness)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;
        var px = new Color32[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                bool edge = x < thickness || y < thickness || x >= sz - thickness || y >= sz - thickness;
                px[y * sz + x] = edge ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    // Minimal aerospace [ ⌝ / ⌞ ] corner calibration brackets (9-sliced)
    private static Texture2D MakeCornerBracketsTex(int sz, int armLen, int thick)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;
        var px = new Color32[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                int dx = Mathf.Min(x, sz - 1 - x);
                int dy = Mathf.Min(y, sz - 1 - y);
                bool hArm = dy < thick && dx < armLen;
                bool vArm = dx < thick && dy < armLen;
                px[y * sz + x] = (hArm || vArm) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeHorizontalFadeTex(int w)
    {
        var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * 4];
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)(w - 1);
            float a = Mathf.Pow(1f - u, 1.85f);
            Color c = new Color(1f, 1f, 1f, a);
            for (int y = 0; y < 4; y++) px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeVerticalFadeTex(int h, bool topOpaque)
    {
        var tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[4 * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            float a = topOpaque ? Mathf.Pow(v, 2.0f) : Mathf.Pow(1f - v, 2.0f);
            Color c = new Color(1f, 1f, 1f, a);
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeVignetteTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = (x / (float)(sz - 1)) * 2f - 1f;
                float v = (y / (float)(sz - 1)) * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.SmoothStep(0.55f, 1.42f, r);
                px[y * sz + x] = new Color(0.02f, 0.025f, 0.032f, a * 0.65f);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Hydrographic acoustic compass dial (concentric range circles + 36 bearing ticks + crosshairs)
    private static Texture2D MakeRadarDialTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        float c = sz * 0.5f;
        float maxR = sz * 0.47f;
        var px = new Color[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float rn = d / maxR;
                float ang = Mathf.Atan2(dy, dx);
                if (ang < 0f) ang += Mathf.PI * 2f;
                float deg = ang * Mathf.Rad2Deg;

                float a = 0f;

                // 3 precision hairline range rings
                float[] rings = { 0.34f, 0.67f, 1.0f };
                float[] ringAlphas = { 0.35f, 0.48f, 0.72f };
                for (int i = 0; i < rings.Length; i++)
                {
                    float distPx = Mathf.Abs(d - rings[i] * maxR);
                    a = Mathf.Max(a, Mathf.Clamp01(1.1f - distPx * 0.85f) * ringAlphas[i]);
                }

                // 36 outer bearing tick marks (longer every 30 deg, boldest every 90 deg)
                if (rn > 0.90f && rn < 1.0f)
                {
                    float mod10 = Mathf.Min(deg % 10f, 10f - (deg % 10f));
                    float mod30 = Mathf.Min(deg % 30f, 30f - (deg % 30f));
                    float mod90 = Mathf.Min(deg % 90f, 90f - (deg % 90f));
                    float arcPx = mod10 * Mathf.Deg2Rad * d;
                    if (arcPx < 1.15f)
                    {
                        if (mod90 < 1f && rn > 0.91f) a = Mathf.Max(a, 0.95f);
                        else if (mod30 < 1f && rn > 0.94f) a = Mathf.Max(a, 0.65f);
                        else if (rn > 0.968f) a = Mathf.Max(a, 0.35f);
                    }
                }

                // Subtle cardinal axis hairlines with inner break
                if (rn > 0.12f && rn < 0.90f)
                {
                    float ax = Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy));
                    if (ax < 0.85f)
                        a = Mathf.Max(a, (1f - ax / 0.85f) * 0.22f);
                }

                // Center acoustic origin reticle
                if (d < 4.5f && d > 2.2f)
                    a = Mathf.Max(a, 0.75f);

                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Angular decaying sonar sweep wedge (rotates smoothly on Main Menu)
    private static Texture2D MakeRadarSweepTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        float c = sz * 0.5f;
        float maxR = sz * 0.47f;
        var px = new Color[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > maxR || d < 3f)
                {
                    px[y * sz + x] = Color.clear;
                    continue;
                }
                // Leading edge along +Y (angle = 0 at top), trailing clockwise over 72 degrees
                float ang = Mathf.Atan2(dx, dy);
                if (ang < 0f) ang += Mathf.PI * 2f;
                float deg = ang * Mathf.Rad2Deg;

                float a = 0f;
                if (deg < 75f)
                {
                    float trail = Mathf.Pow(1f - deg / 75f, 2.4f);
                    float radial = Mathf.SmoothStep(0.05f, 1f, d / maxR);
                    a = trail * radial * 0.36f;
                    // Crisp leading ray line
                    float leadPx = deg * Mathf.Deg2Rad * d;
                    if (leadPx < 1.5f)
                        a = Mathf.Max(a, (1f - leadPx / 1.5f) * 0.85f);
                }
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeCircleTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float r = sz * 0.46f;
        float c = sz * 0.5f;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float a = Mathf.Clamp01((r - d) * 0.85f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeSonarIconTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = sz * 0.5f;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d < sz * 0.075f ? 1f : 0f;
                float thick = sz * 0.026f;
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - sz * 0.22f) / thick));
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - sz * 0.36f) / thick) * 0.8f);
                float ang = Mathf.Atan2(dy, dx);
                if (Mathf.Abs(Mathf.Sin(ang * 2f)) > 0.26f)
                    a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - sz * 0.47f) / (thick * 0.85f)) * 0.55f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakePulseIconTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = sz * 0.5f;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = Mathf.Abs(x - c);
                float dy = Mathf.Abs(y - c);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = (dx + dy < sz * 0.11f) ? 1f : 0f;
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - sz * 0.30f) / (sz * 0.024f)) * 0.8f);
                bool hTick = dy < sz * 0.022f && dx > sz * 0.18f && dx < sz * 0.45f;
                bool vTick = dx < sz * 0.022f && dy > sz * 0.18f && dy < sz * 0.45f;
                if (hTick || vTick) a = 1f;
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
