using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

public class EchoHud : MonoBehaviour
{
    public static readonly List<Func<string>> Panels = new List<Func<string>>();
    public static bool EditingInput { get; private set; }
    public static bool PointerOverUi { get; private set; }
    public static string LastFlash { get; private set; } = string.Empty;
    public static bool HostLeftBanner { get; private set; }
    public static string ActiveRelayCode { get; private set; } = string.Empty;

    private static string _flashText = string.Empty;
    private static float _flashUntil;

    private NetworkManager _manager;
    private string _address = "127.0.0.1";
    private string _portText = "7770";
    private string _relayInput = string.Empty;
    private string _relayStatus = string.Empty;
    private bool _relayBusy;
    private bool _wasClientConnected;
    private bool _userDisconnected;

    private GUIStyle _dockStyle;
    private GUIStyle _cardStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _subHeaderStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _mutedStyle;
    private GUIStyle _badgeStyle;
    private GUIStyle _buttonStyle;
    private GUIStyle _accentButtonStyle;
    private GUIStyle _dangerButtonStyle;
    private GUIStyle _fieldStyle;
    private GUIStyle _scoreNumStyle;
    private GUIStyle _scoreSideStyle;
    private GUIStyle _bannerStyle;
    private GUIStyle _alertStyle;
    private GUIStyle _legendStyle;

    private Texture2D _glassDarkTex;
    private Texture2D _cardTex;
    private Texture2D _btnTex;
    private Texture2D _btnHoverTex;
    private Texture2D _accentBtnTex;
    private Texture2D _dangerBtnTex;
    private Texture2D _fieldTex;
    private Texture2D _bannerTex;
    private Texture2D _alertTex;
    private Texture2D _whiteTex;

    public static void Flash(string text)
    {
        _flashText = text;
        LastFlash = text;
        _flashUntil = Time.unscaledTime + 3.0f;
        Debug.Log($"[EchoHud] {text}");
    }

    private void Start()
    {
        _manager = FindFirstObjectByType<NetworkManager>();
        if (_manager != null)
            _manager.ClientManager.OnClientConnectionState += OnClientStateChanged;
    }

    private void OnDestroy()
    {
        if (_manager != null)
            _manager.ClientManager.OnClientConnectionState -= OnClientStateChanged;
    }

    private void OnClientStateChanged(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            _wasClientConnected = true;
            _userDisconnected = false;
            HostLeftBanner = false;
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            if (_wasClientConnected && !_userDisconnected && (_manager == null || !_manager.IsServerStarted))
            {
                HostLeftBanner = true;
                EchoAudio.PlayCheatRefused();
                Flash(EchoMode.DedicatedOnly ? "SERVER STOPPED — CONNECTION LOST" : "HOST LEFT — CONNECTION LOST");
            }
            _wasClientConnected = false;
        }
    }

    public async void StartRelayHost()
    {
        if (_manager == null || _relayBusy || EchoMode.DedicatedOnly) return;
        _relayBusy = true;
        _relayStatus = "Allocating Unity Relay...";
        HostLeftBanner = false;
        try
        {
            string code = await EchoRelayLink.HostAsync(_manager, 3);
            ActiveRelayCode = code;
            _relayStatus = $"Relay live — Share code: {code}";
            Flash($"RELAY HOST READY — CODE: {code}");
        }
        catch (Exception ex)
        {
            _relayStatus = $"Relay error: {ex.Message}";
            Debug.LogException(ex);
        }
        finally { _relayBusy = false; }
    }

    public async void JoinRelay(string code)
    {
        if (_manager == null || _relayBusy || EchoMode.DedicatedOnly) return;
        _relayBusy = true;
        _relayStatus = "Joining Unity Relay...";
        HostLeftBanner = false;
        try
        {
            await EchoRelayLink.JoinAsync(_manager, code);
            ActiveRelayCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            _relayStatus = $"Connected via Relay ({ActiveRelayCode})";
            Flash($"JOINED RELAY {ActiveRelayCode}");
        }
        catch (Exception ex)
        {
            _relayStatus = $"Relay join error: {ex.Message}";
            Debug.LogException(ex);
        }
        finally { _relayBusy = false; }
    }

    public void SetSimulatedLatency(long ms)
    {
        if (_manager == null) return;
        var sim = _manager.TransportManager.LatencySimulator;
        sim.SetLatency(ms);
        sim.SetEnabled(ms > 0);
        Flash(ms > 0 ? $"LATENCY SIMULATOR: {ms} ms ON" : "LATENCY SIMULATOR: OFF");
    }

    public void StopAllConnections()
    {
        if (_manager == null) return;
        _userDisconnected = true;
        HostLeftBanner = false;
        ActiveRelayCode = string.Empty;
        if (_manager.IsClientStarted) _manager.ClientManager.StopConnection();
        if (_manager.IsServerStarted) _manager.ServerManager.StopConnection(true);
    }

    private void EnsureStyles()
    {
        if (_dockStyle != null) return;

        _whiteTex = MakeTex(Color.white);
        _glassDarkTex = MakeBorderedTex(new Color(0.025f, 0.042f, 0.082f, 0.90f), new Color(0.14f, 0.56f, 0.78f, 0.55f));
        _cardTex = MakeBorderedTex(new Color(0.055f, 0.085f, 0.145f, 0.85f), new Color(0.18f, 0.35f, 0.55f, 0.45f));
        _btnTex = MakeBorderedTex(new Color(0.09f, 0.15f, 0.25f, 0.95f), new Color(0.24f, 0.65f, 0.88f, 0.65f));
        _btnHoverTex = MakeBorderedTex(new Color(0.14f, 0.25f, 0.39f, 0.98f), new Color(0.32f, 0.86f, 1.0f, 0.95f));
        _accentBtnTex = MakeBorderedTex(new Color(0.06f, 0.32f, 0.44f, 0.96f), new Color(0.22f, 0.90f, 1.0f, 0.95f));
        _dangerBtnTex = MakeBorderedTex(new Color(0.42f, 0.08f, 0.12f, 0.95f), new Color(0.95f, 0.30f, 0.35f, 0.9f));
        _fieldTex = MakeBorderedTex(new Color(0.02f, 0.035f, 0.065f, 0.98f), new Color(0.22f, 0.46f, 0.68f, 0.7f));
        _bannerTex = MakeBorderedTex(new Color(0.04f, 0.07f, 0.13f, 0.94f), new Color(1.0f, 0.76f, 0.22f, 0.95f));
        _alertTex = MakeBorderedTex(new Color(0.58f, 0.05f, 0.10f, 0.96f), new Color(1.0f, 0.35f, 0.35f, 1.0f));

        _dockStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
        _dockStyle.normal.background = _glassDarkTex;

        _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
        _cardStyle.normal.background = _cardTex;

        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
        _titleStyle.normal.textColor = new Color(0.25f, 0.93f, 1.0f);

        _subHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold };
        _subHeaderStyle.normal.textColor = new Color(0.52f, 0.76f, 0.96f);

        _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, richText = true };
        _labelStyle.normal.textColor = new Color(0.88f, 0.93f, 0.99f);

        _mutedStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, wordWrap = true, richText = true };
        _mutedStyle.normal.textColor = new Color(0.58f, 0.69f, 0.84f);

        _badgeStyle = new GUIStyle(GUI.skin.box) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(6, 6, 3, 3) };
        _badgeStyle.normal.background = _cardTex;
        _badgeStyle.normal.textColor = new Color(0.35f, 0.92f, 1f);

        _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold, fixedHeight = 26 };
        _buttonStyle.normal.background = _btnTex;
        _buttonStyle.hover.background = _btnHoverTex;
        _buttonStyle.active.background = _accentBtnTex;
        _buttonStyle.normal.textColor = new Color(0.90f, 0.96f, 1.0f);
        _buttonStyle.hover.textColor = Color.white;

        _accentButtonStyle = new GUIStyle(_buttonStyle);
        _accentButtonStyle.normal.background = _accentBtnTex;
        _accentButtonStyle.normal.textColor = Color.white;

        _dangerButtonStyle = new GUIStyle(_buttonStyle);
        _dangerButtonStyle.normal.background = _dangerBtnTex;
        _dangerButtonStyle.normal.textColor = Color.white;

        _fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 11, alignment = TextAnchor.MiddleLeft, fixedHeight = 24, padding = new RectOffset(6, 6, 2, 2) };
        _fieldStyle.normal.background = _fieldTex;
        _fieldStyle.focused.background = _btnHoverTex;
        _fieldStyle.normal.textColor = Color.white;
        _fieldStyle.focused.textColor = Color.white;

        _scoreNumStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _scoreNumStyle.normal.textColor = Color.white;

        _scoreSideStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

        _bannerStyle = new GUIStyle(GUI.skin.box) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _bannerStyle.normal.background = _bannerTex;
        _bannerStyle.normal.textColor = new Color(1.0f, 0.88f, 0.35f);

        _alertStyle = new GUIStyle(GUI.skin.box) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _alertStyle.normal.background = _alertTex;
        _alertStyle.normal.textColor = Color.white;

        _legendStyle = new GUIStyle(GUI.skin.box) { fontSize = 10, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(8, 8, 4, 4) };
        _legendStyle.normal.background = _glassDarkTex;
        _legendStyle.normal.textColor = new Color(0.75f, 0.86f, 0.98f);
    }

    private static Texture2D MakeTex(Color col)
    {
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, col);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeBorderedTex(Color fill, Color border)
    {
        const int sz = 16;
        var tex = new Texture2D(sz, sz);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
                tex.SetPixel(x, y, (x == 0 || y == 0 || x == sz - 1 || y == sz - 1) ? border : fill);
        tex.Apply();
        return tex;
    }

    private void OnGUI()
    {
        EnsureStyles();
        if (_manager == null) _manager = FindFirstObjectByType<NetworkManager>();

        bool serverOn = _manager != null && _manager.IsServerStarted;
        bool clientOn = _manager != null && _manager.IsClientStarted;
        bool isHost = serverOn && clientOn;
        long rtt = (clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
        var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;
        bool simOn = sim != null && sim.GetEnabled() && sim.GetLatency() > 0;

        float dockW = 310f;
        Rect panelRect = new Rect(12, 12, dockW, Screen.height - 24);
        PointerOverUi = panelRect.Contains(Event.current.mousePosition);

        // --- LEFT TACTICAL COMMAND DOCK ---
        GUILayout.BeginArea(panelRect, _dockStyle);
        GUILayout.Label("ECHO // SONAR HUNT", _titleStyle);
        GUILayout.Label(
            EchoMode.DedicatedOnly ? "Mode: PART A — DEDICATED SERVER" : "Mode: PART B — LISTEN SERVER (+ RELAY)",
            _badgeStyle
        );
        GUILayout.Space(6);

        // Telemetry Card
        GUILayout.BeginVertical(_cardStyle);
        string role = isHost ? "<color=#3DF2FF>LISTEN HOST (Server + Player)</color>"
            : serverOn ? "<color=#3DF2FF>DEDICATED SERVER</color>"
            : clientOn ? (EchoPlayer.Local != null
                ? $"<color={(EchoPlayer.Local.Side.Value == 0 ? "#3DF2FF" : EchoPlayer.Local.Side.Value == 1 ? "#FF9E3D" : "#9BB2D1")}>CLIENT ({EchoMode.SideName(EchoPlayer.Local.Side.Value)})</color>"
                : "CLIENT (Connected)")
            : "<color=#8FA6C4>DISCONNECTED</color>";
        GUILayout.Label($"Role: {role}", _labelStyle);

        string rttColor = isHost || rtt < 60 ? "#3EF5A2" : rtt < 130 ? "#FFD24C" : "#FF5A67";
        string rttStr = isHost ? "0 ms (Host)" : clientOn ? $"{rtt} ms" : "--";
        GUILayout.Label($"RTT: <color={rttColor}><b>{rttStr}</b></color>   |   Tick: <b>30 Hz</b>   |   Players: <b>{EchoPlayer.All.Count}</b>", _labelStyle);

        if (EchoPlayer.Local != null)
        {
            var lp = EchoPlayer.Local;
            string stealthBadge = lp.IsRevealedNow ? "<color=#FF6B6B><b>PINGED!</b></color>" : "<color=#3EF5A2><b>CLOAKED</b></color>";
            string cheatColor = lp.RejectedCheats.Value > 0 ? "#FFD24C" : "#8FA6C4";
            GUILayout.Label($"Stealth: {stealthBadge}   |   Refused Cheats: <color={cheatColor}><b>{lp.RejectedCheats.Value}</b></color>", _labelStyle);
        }
        GUILayout.EndVertical();

        GUILayout.Space(6);

        // Connection Controls
        if (!serverOn && !clientOn)
        {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("DIRECT CONNECTION", _subHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP", _mutedStyle, GUILayout.Width(18));
            GUI.SetNextControlName("EchoIpField");
            _address = GUILayout.TextField(_address, _fieldStyle, GUILayout.Width(148));
            GUILayout.Label("Port", _mutedStyle, GUILayout.Width(28));
            GUI.SetNextControlName("EchoPortField");
            _portText = GUILayout.TextField(_portText, _fieldStyle, GUILayout.Width(58));
            GUILayout.EndHorizontal();

            ushort port = ushort.TryParse(_portText, out ushort p) ? p : (ushort)7770;
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (!EchoMode.DedicatedOnly && GUILayout.Button("Start Host", _accentButtonStyle))
            {
                HostLeftBanner = false;
                EchoBootstrap.ConfigureDirect(_manager, "127.0.0.1", port, "0.0.0.0");
                _manager.ServerManager.StartConnection();
                _manager.ClientManager.StartConnection();
            }
            if (GUILayout.Button("Join IP", _buttonStyle))
            {
                HostLeftBanner = false;
                EchoBootstrap.ConfigureDirect(_manager, _address.Trim(), port, string.Empty);
                _manager.ClientManager.StartConnection();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            if (!EchoMode.DedicatedOnly)
            {
                GUILayout.Space(6);
                GUILayout.BeginVertical(_cardStyle);
                GUILayout.Label("UNITY RELAY (INTERNET BONUS +5)", _subHeaderStyle);
                GUI.enabled = !_relayBusy;
                if (GUILayout.Button("Host via Unity Relay", _accentButtonStyle))
                    StartRelayHost();
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("EchoRelayField");
                _relayInput = GUILayout.TextField(_relayInput, _fieldStyle, GUILayout.Width(120)).ToUpperInvariant();
                if (GUILayout.Button("Join Relay Code", _buttonStyle))
                    JoinRelay(_relayInput);
                GUILayout.EndHorizontal();
                GUI.enabled = true;
                GUILayout.EndVertical();
            }
        }
        else
        {
            if (!string.IsNullOrEmpty(ActiveRelayCode))
            {
                GUILayout.BeginVertical(_cardStyle);
                GUILayout.Label("UNITY RELAY JOIN CODE", _subHeaderStyle);
                GUILayout.Label($"RELAY JOIN CODE:  {ActiveRelayCode}", _titleStyle);
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }

            string stopLabel = isHost ? "Stop Host (Disconnects Guests)" : serverOn ? "Stop Server" : "Disconnect";
            if (GUILayout.Button(stopLabel, _dangerButtonStyle))
                StopAllConnections();
        }

        if (!string.IsNullOrEmpty(_relayStatus))
            GUILayout.Label(_relayStatus, _mutedStyle);

        GUILayout.Space(6);
        // Network Lab Controls (150ms Latency & Mitigation)
        GUILayout.BeginVertical(_cardStyle);
        GUILayout.Label("NETWORK LAB CONTROLS", _subHeaderStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(simOn ? "150ms Sim: ON" : "150ms Sim: OFF", simOn ? _dangerButtonStyle : _buttonStyle))
            SetSimulatedLatency(simOn ? 0 : 160);
        if (GUILayout.Button(EchoPlayer.MitigationEnabled ? "Mitigation: ON" : "Mitigation: OFF", EchoPlayer.MitigationEnabled ? _accentButtonStyle : _buttonStyle))
        {
            EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
            Flash(EchoPlayer.MitigationEnabled ? "MITIGATION ON (3-Tick Interp + Sonar Cue)" : "MITIGATION OFF (Raw Snapshots)");
        }
        GUILayout.EndHorizontal();
        GUILayout.EndVertical();

        GUILayout.Space(6);
        // Live Tactical Event Feed
        GUILayout.BeginVertical(_cardStyle, GUILayout.ExpandHeight(true));
        GUILayout.Label("TACTICAL EVENT FEED", _subHeaderStyle);
        for (int i = 0; i < Panels.Count; i++)
        {
            string text = Panels[i]?.Invoke();
            if (!string.IsNullOrEmpty(text)) GUILayout.Label(text, _labelStyle);
        }
        GUILayout.EndVertical();

        GUILayout.EndArea();

        string focused = GUI.GetNameOfFocusedControl();
        EditingInput = focused == "EchoIpField" || focused == "EchoPortField" || focused == "EchoRelayField";

        // Arena horizontal center (right of the left dock)
        float arenaLeft = dockW + 24f;
        float arenaW = Screen.width - arenaLeft - 14f;
        float arenaCenterX = arenaLeft + arenaW * 0.5f;

        // --- TOP-CENTER ESPORTS BROADCAST SCOREBOARD ---
        if ((serverOn || clientOn) && EchoGameState.Instance != null)
        {
            var gs = EchoGameState.Instance;
            float sbW = 430f;
            float sbH = 56f;
            Rect sbRect = new Rect(arenaCenterX - sbW * 0.5f, 12f, sbW, sbH);
            GUI.Box(sbRect, GUIContent.none, _dockStyle);

            // Cyan label + score pips
            _scoreSideStyle.normal.textColor = EchoMode.ColorForSide(0);
            GUI.Label(new Rect(sbRect.x + 10, sbRect.y + 8, 92, 20), "CYAN", _scoreSideStyle);
            DrawScorePips(sbRect.x + 26, sbRect.y + 32, gs.Score0.Value, EchoMode.ColorForSide(0));

            // Center score & round
            GUI.Label(new Rect(sbRect.x + 125, sbRect.y + 4, 180, 30), $"{gs.Score0.Value}  :  {gs.Score1.Value}", _scoreNumStyle);
            string subLine = gs.WinnerSide.Value >= 0
                ? $"WINNER: {EchoMode.SideName(gs.WinnerSide.Value)}"
                : $"ROUND {gs.RoundNumber.Value}  ·  FIRST TO {EchoMode.HitsToWin}";
            var subCenter = new GUIStyle(_mutedStyle) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(sbRect.x + 115, sbRect.y + 36, 200, 16), subLine, subCenter);

            // Amber label + score pips
            _scoreSideStyle.normal.textColor = EchoMode.ColorForSide(1);
            GUI.Label(new Rect(sbRect.xMax - 102, sbRect.y + 8, 92, 20), "AMBER", _scoreSideStyle);
            DrawScorePips(sbRect.xMax - 86, sbRect.y + 32, gs.Score1.Value, EchoMode.ColorForSide(1));
        }

        // --- FLASH TOAST BANNER (below scoreboard) ---
        if (Time.unscaledTime < _flashUntil && !string.IsNullOrEmpty(_flashText))
        {
            float bw = Mathf.Min(arenaW - 20f, 640f);
            Rect banner = new Rect(arenaCenterX - bw * 0.5f, 76f, bw, 34f);
            GUI.Box(banner, _flashText, _bannerStyle);
        }

        // --- BOTTOM-CENTER ABILITY COOLDOWN BARS ---
        if (clientOn && EchoPlayer.Local != null && EchoPlayer.Local.Side.Value < 2)
        {
            var lp = EchoPlayer.Local;
            Color sideCol = EchoMode.ColorForSide(lp.Side.Value);
            float barW = 195f;
            float gap = 14f;
            float totalW = barW * 2f + gap;
            float bx = arenaCenterX - totalW * 0.5f;
            float by = Screen.height - 96f;

            float sonarFrac = 1f - Mathf.Clamp01(lp.SonarCooldownRemaining / EchoPlayer.SonarCooldown);
            string sonarLabel = lp.SonarCooldownRemaining <= 0.05f ? "[SPACE] SONAR  ·  READY" : $"[SPACE] SONAR  ·  {lp.SonarCooldownRemaining:0.0}s";
            DrawAbilityBar(new Rect(bx, by, barW, 30f), sonarFrac, sonarLabel, sideCol);

            float fireFrac = 1f - Mathf.Clamp01(lp.FireCooldownRemaining / EchoPlayer.FireCooldown);
            string fireLabel = lp.FireCooldownRemaining <= 0.05f ? "[LMB / F] PULSE  ·  READY" : $"[LMB / F] PULSE  ·  {lp.FireCooldownRemaining:0.0}s";
            DrawAbilityBar(new Rect(bx + barW + gap, by, barW, 30f), fireFrac, fireLabel, Color.Lerp(sideCol, Color.white, 0.25f));
        }

        // --- BOTTOM COMPACT CONTROLS & CHEAT LEGEND (above Development Build watermark) ---
        float legW = Mathf.Min(arenaW - 20f, 560f);
        Rect legendRect = new Rect(arenaCenterX - legW * 0.5f, Screen.height - 58f, legW, 36f);
        GUI.Box(legendRect,
            "WASD: Move   ·   Mouse: Aim   ·   SPACE: Sonar Pulse   ·   LMB / F: Pulse Shot\n" +
            "Cheat Demo Keys  ->  [C] 12x Spam   ·   [X] 50x Speed   ·   [T] Teleport   ·   [G] Score=9",
            _legendStyle);

        // --- FULL ALERT OVERLAY ON HOST DISCONNECT ---
        if (HostLeftBanner)
        {
            Rect alert = new Rect(arenaLeft + 24f, Screen.height * 0.42f, arenaW - 48f, 82f);
            GUI.Box(alert, EchoMode.DedicatedOnly ? "DEDICATED SERVER STOPPED\nCONNECTION LOST" : "HOST LEFT — CONNECTION LOST", _alertStyle);
        }
    }

    private void DrawScorePips(float startX, float y, int score, Color color)
    {
        for (int i = 0; i < EchoMode.HitsToWin; i++)
        {
            Rect pip = new Rect(startX + i * 20f, y, 13f, 10f);
            Color prev = GUI.color;
            GUI.color = i < score ? color : new Color(0.18f, 0.24f, 0.34f, 0.85f);
            GUI.DrawTexture(pip, _whiteTex);
            GUI.color = prev;
        }
    }

    private void DrawAbilityBar(Rect rect, float fillFrac, string label, Color fillColor)
    {
        GUI.Box(rect, GUIContent.none, _cardStyle);
        Rect inner = new Rect(rect.x + 3f, rect.y + 3f, (rect.width - 6f) * Mathf.Clamp01(fillFrac), rect.height - 6f);
        Color prev = GUI.color;
        GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillFrac >= 0.99f ? 0.50f : 0.26f);
        GUI.DrawTexture(inner, _whiteTex);
        GUI.color = prev;

        var txtStyle = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 11 };
        GUI.Label(rect, label, txtStyle);
    }
}
