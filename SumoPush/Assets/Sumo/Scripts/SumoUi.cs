using UnityEngine;

/// <summary>
/// Shared IMGUI look for the front-end menu and the in-game HUD. Everything is drawn with
/// the built-in skin, so the project still needs no UI assets.
/// </summary>
public static class SumoUi
{
    public static readonly Color Blue = new Color(0.25f, 0.55f, 1f);
    public static readonly Color Orange = new Color(1f, 0.55f, 0.2f);
    public static readonly Color Accent = new Color(1f, 0.86f, 0.35f);
    public static readonly Color Dim = new Color(0.65f, 0.7f, 0.8f);
    public static readonly Color Ink = new Color(0.03f, 0.045f, 0.075f, 0.92f);

    public static GUIStyle Title;
    public static GUIStyle Heading;
    public static GUIStyle Body;
    public static GUIStyle Small;
    public static GUIStyle Big;
    public static GUIStyle Centred;
    public static GUIStyle ButtonStyle;
    public static GUIStyle ButtonSmallStyle;
    public static GUIStyle Field;

    private static bool _ready;

    public static void Init()
    {
        if (_ready) return;
        _ready = true;

        Title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 56,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
        };
        Heading = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
        Body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
        Small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        Big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
        Centred = new GUIStyle(GUI.skin.label)
        {
            fontSize = 52,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        ButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(12, 12, 8, 8),
        };
        ButtonSmallStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        Field = new GUIStyle(GUI.skin.textField) { fontSize = 15, padding = new RectOffset(8, 8, 6, 6) };
    }

    public static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    /// <summary>Draws a label scaled around its own centre (for pop-in animations).</summary>
    public static void DrawScaledLabel(Rect rect, string text, GUIStyle style, Color colour, float scale)
    {
        if (Event.current.type != EventType.Repaint) return;
        Matrix4x4 previous = GUI.matrix;
        // Post-multiply: the pop scale must apply in the label's own space, after the
        // HUD's uniform matrix scale, or the centre drifts at high resolutions.
        GUI.matrix = GUI.matrix * Matrix4x4.TRS(rect.center, Quaternion.identity, new Vector3(scale, scale, 1f));
        Color previousColour = GUI.color;
        GUI.color = colour;
        GUI.Label(rect, text, style);
        GUI.color = previousColour;
        GUI.matrix = previous;
    }

    /// <summary>A faint highlight over the control under the mouse.</summary>
    public static void HoverGlow(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.1f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    public static void Label(string text, GUIStyle style, Color colour)
    {
        Color previous = GUI.color;
        GUI.color = colour;
        GUILayout.Label(text, style);
        GUI.color = previous;
    }

    public static bool Button(string text, Color tint, float height = 36f)
    {
        Color previous = GUI.backgroundColor;
        GUI.backgroundColor = tint;
        bool pressed = GUILayout.Button(text, ButtonStyle, GUILayout.Height(height));
        GUI.backgroundColor = previous;
        HoverGlow(GUILayoutUtility.GetLastRect());
        return pressed;
    }

    public static void Panel(float x, float y, float width, float height)
    {
        Color previous = GUI.color;
        GUI.color = Ink;
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    public static void DimBackground(float width, float height)
    {
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f);
        GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
