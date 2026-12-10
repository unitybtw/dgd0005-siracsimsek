using UnityEngine;

public static class EchoUiArt
{
    private static Font _fontRegular;
    private static Font _fontBold;
    private static Sprite _solid;
    private static Sprite _chamferPanel;
    private static Sprite _chamferOutline;
    private static Sprite _leftGradient;
    private static Sprite _topGradient;
    private static Sprite _centerGradient;
    private static Sprite _circleSprite;
    private static Sprite _sonarIcon;
    private static Sprite _pulseIcon;

    public static Font FontRegular
    {
        get
        {
            if (_fontRegular == null)
            {
                _fontRegular = LoadBestFont(new[] { "Avenir Next", "Helvetica Neue", "Segoe UI", "Arial" }, 24)
                    ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return _fontRegular;
        }
    }

    public static Font FontBold
    {
        get
        {
            if (_fontBold == null)
            {
                _fontBold = LoadBestFont(new[] { "Avenir Next Demi Bold", "Helvetica Neue Medium", "Segoe UI Semibold", "Arial Bold", "Helvetica Neue" }, 24)
                    ?? FontRegular;
            }
            return _fontBold;
        }
    }

    private static Font LoadBestFont(string[] candidates, int size)
    {
        try
        {
            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string want in candidates)
            {
                foreach (string inst in installed)
                {
                    if (string.Equals(inst, want, System.StringComparison.OrdinalIgnoreCase))
                        return Font.CreateDynamicFontFromOSFont(inst, size);
                }
            }
        }
        catch { }
        return null;
    }

    public static Sprite Solid => _solid ??= MakeSprite(MakeSolidTex(Color.white), Vector4.zero);

    // Sleek 9-sliced chamfered sci-fi container (subtle 10px cut corners, crisp 1px border)
    public static Sprite ChamferPanel => _chamferPanel ??= MakeSprite(MakeChamferTex(64, 9, true, 1), new Vector4(16, 16, 16, 16));

    public static Sprite ChamferOutline => _chamferOutline ??= MakeSprite(MakeChamferTex(64, 9, false, 2), new Vector4(16, 16, 16, 16));

    // Soft cinematic left-to-right fade for title & pause screens
    public static Sprite LeftGradient => _leftGradient ??= MakeSprite(MakeHorizontalGradientTex(256), Vector4.zero);

    // Soft top vignette strip for HUD readability without heavy boxes
    public static Sprite TopGradient => _topGradient ??= MakeSprite(MakeVerticalGradientTex(128, topOpaque: true), Vector4.zero);

    // Subtle center-weighted horizontal gradient for toast banners
    public static Sprite CenterGradient => _centerGradient ??= MakeSprite(MakeCenterGradientTex(256), Vector4.zero);

    public static Sprite Circle => _circleSprite ??= MakeSprite(MakeCircleTex(64), Vector4.zero);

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

    private static Texture2D MakeChamferTex(int size, int cut, bool filled, int borderWidth)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Min(x, size - 1 - x);
                int dy = Mathf.Min(y, size - 1 - y);
                int manhattan = dx + dy;
                bool inside = manhattan >= cut;
                if (!inside)
                {
                    px[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }
                bool isBorder = dx < borderWidth || dy < borderWidth || manhattan < cut + borderWidth + 1;
                if (filled)
                    px[y * size + x] = new Color32(255, 255, 255, 255);
                else
                    px[y * size + x] = isBorder ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeHorizontalGradientTex(int w)
    {
        var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * 4];
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)(w - 1);
            // Solid dark on left 32%, smoothly fading to almost transparent across the right arena
            float a = u < 0.28f ? 0.92f : Mathf.Lerp(0.92f, 0.08f, Mathf.SmoothStep(0f, 1f, (u - 0.28f) / 0.72f));
            Color c = new Color(1f, 1f, 1f, a);
            for (int y = 0; y < 4; y++) px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeVerticalGradientTex(int h, bool topOpaque)
    {
        var tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[4 * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            float a = topOpaque ? Mathf.Pow(v, 1.8f) : Mathf.Pow(1f - v, 1.8f);
            Color c = new Color(1f, 1f, 1f, a);
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeCenterGradientTex(int w)
    {
        var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * 4];
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)(w - 1);
            float dist = Mathf.Abs(u - 0.5f) * 2f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - dist), 1.35f);
            Color c = new Color(1f, 1f, 1f, a);
            for (int y = 0; y < 4; y++) px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeCircleTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float r = sz * 0.48f;
        float c = sz * 0.5f;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float a = Mathf.Clamp01((r - d) * 0.8f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Crisp vector-style concentric sonar pulse icon
    private static Texture2D MakeSonarIconTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = sz * 0.5f;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 0f;
                // Center dot
                if (d < sz * 0.09f) a = 1f;
                // 3 clean radar rings
                float r1 = sz * 0.21f;
                float r2 = sz * 0.34f;
                float r3 = sz * 0.45f;
                float thick = sz * 0.032f;
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - r1) / thick));
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - r2) / thick) * 0.85f);
                // Outer ring with tactical 4-quadrant gaps
                float ang = Mathf.Atan2(dy, dx);
                bool gap = Mathf.Abs(Mathf.Sin(ang * 2f)) < 0.22f;
                if (!gap)
                    a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - r3) / (thick * 0.9f)) * 0.65f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // Crisp vector-style tactical crosshair / energy bolt reticle icon
    private static Texture2D MakePulseIconTex(int sz)
    {
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = sz * 0.5f;
        var px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = Mathf.Abs(x - c);
                float dy = Mathf.Abs(y - c);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 0f;
                // Diamond core
                if (dx + dy < sz * 0.13f) a = 1f;
                // Outer precision ring
                float r = sz * 0.30f;
                a = Mathf.Max(a, Mathf.Clamp01(1f - Mathf.Abs(d - r) / (sz * 0.028f)) * 0.85f);
                // 4 crosshair ticks
                bool hTick = dy < sz * 0.028f && dx > sz * 0.19f && dx < sz * 0.44f;
                bool vTick = dx < sz * 0.028f && dy > sz * 0.19f && dy < sz * 0.44f;
                if (hTick || vTick) a = 1f;
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
