using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

public class EchoHud : MonoBehaviour
{
    public static readonly List<Func<string>> Panels = new List<Func<string>>();
    public static bool EditingInput { get; private set; }
    public static bool PointerOverUi { get; private set; }
    public static bool BlocksGameplayInput { get; private set; }
    public static bool IsOnMainMenu { get; private set; }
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
    private bool _pauseOpen;
    private bool _showHowToPlay;

    // Styles & procedural textures
    private GUIStyle _modalStyle;
    private GUIStyle _cardStyle;
    private GUIStyle _pillStyle;
    private GUIStyle _heroTitleStyle;
    private GUIStyle _heroSubStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _subHeaderStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _centerLabelStyle;
    private GUIStyle _mutedStyle;
    private GUIStyle _centerMutedStyle;
    private GUIStyle _badgeStyle;
    private GUIStyle _buttonStyle;
    private GUIStyle _accentButtonStyle;
    private GUIStyle _dangerButtonStyle;
    private GUIStyle _fieldStyle;
    private GUIStyle _scoreNumStyle;
    private GUIStyle _scoreSideStyle;
    private GUIStyle _bannerStyle;
    private GUIStyle _alertTitleStyle;
    private GUIStyle _legendStyle;

    private Texture2D _whiteTex;
    private Texture2D _scrimTex;
    private Texture2D _modalTex;
    private Texture2D _cardTex;
    private Texture2D _pillTex;
    private Texture2D _btnTex;
    private Texture2D _btnHoverTex;
    private Texture2D _accentBtnTex;
    private Texture2D _dangerBtnTex;
    private Texture2D _fieldTex;
    private Texture2D _bannerTex;
    private Texture2D _alertCardTex;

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

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (HostLeftBanner)
            {
                HostLeftBanner = false;
            }
            else if (IsConnected())
            {
                TogglePauseMenu();
            }
            else if (_showHowToPlay)
            {
                _showHowToPlay = false;
            }
        }
    }

    private bool IsConnected()
    {
        if (_manager == null) _manager = FindFirstObjectByType<NetworkManager>();
        return _manager != null && (_manager.IsServerStarted || _manager.IsClientStarted);
    }

    public void TogglePauseMenu()
    {
        if (!IsConnected()) return;
        _pauseOpen = !_pauseOpen;
    }

    private void OnClientStateChanged(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            _wasClientConnected = true;
            _userDisconnected = false;
            HostLeftBanner = false;
            _pauseOpen = false;
            _showHowToPlay = false;
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            _pauseOpen = false;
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
            _pauseOpen = false;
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
            _pauseOpen = false;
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
        _pauseOpen = false;
        HostLeftBanner = false;
        ActiveRelayCode = string.Empty;
        _relayStatus = string.Empty;
        if (_manager.IsClientStarted) _manager.ClientManager.StopConnection();
        if (_manager.IsServerStarted) _manager.ServerManager.StopConnection(true);
    }

    private void QuitGame()
    {
        StopAllConnections();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void EnsureStyles()
    {
        if (_modalStyle != null) return;

        _whiteTex = MakeTex(Color.white);
        _scrimTex = MakeTex(new Color(0.012f, 0.020f, 0.042f, 0.64f));
        _modalTex = MakeBorderedTex(new Color(0.024f, 0.042f, 0.084f, 0.94f), new Color(0.18f, 0.72f, 0.94f, 0.80f));
        _cardTex = MakeBorderedTex(new Color(0.045f, 0.075f, 0.135f, 0.88f), new Color(0.18f, 0.42f, 0.64f, 0.50f));
        _pillTex = MakeBorderedTex(new Color(0.022f, 0.038f, 0.076f, 0.88f), new Color(0.16f, 0.56f, 0.80f, 0.60f));
        _btnTex = MakeBorderedTex(new Color(0.08f, 0.14f, 0.24f, 0.95f), new Color(0.24f, 0.66f, 0.90f, 0.68f));
        _btnHoverTex = MakeBorderedTex(new Color(0.13f, 0.24f, 0.39f, 0.98f), new Color(0.32f, 0.88f, 1.0f, 0.98f));
        _accentBtnTex = MakeBorderedTex(new Color(0.05f, 0.34f, 0.48f, 0.96f), new Color(0.22f, 0.92f, 1.0f, 0.98f));
        _dangerBtnTex = MakeBorderedTex(new Color(0.46f, 0.07f, 0.12f, 0.96f), new Color(0.98f, 0.32f, 0.36f, 0.95f));
        _fieldTex = MakeBorderedTex(new Color(0.018f, 0.030f, 0.060f, 0.98f), new Color(0.22f, 0.50f, 0.74f, 0.75f));
        _bannerTex = MakeBorderedTex(new Color(0.035f, 0.062f, 0.12f, 0.94f), new Color(1.0f, 0.78f, 0.24f, 0.95f));
        _alertCardTex = MakeBorderedTex(new Color(0.32f, 0.04f, 0.08f, 0.96f), new Color(1.0f, 0.32f, 0.36f, 1.0f));

        _modalStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(20, 20, 16, 16) };
        _modalStyle.normal.background = _modalTex;

        _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
        _cardStyle.normal.background = _cardTex;

        _pillStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 7, 7) };
        _pillStyle.normal.background = _pillTex;

        _heroTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _heroTitleStyle.normal.textColor = new Color(0.28f, 0.94f, 1.0f);

        _heroSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _heroSubStyle.normal.textColor = new Color(0.68f, 0.82f, 0.96f);

        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        _titleStyle.normal.textColor = new Color(0.26f, 0.94f, 1.0f);

        _subHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold };
        _subHeaderStyle.normal.textColor = new Color(0.48f, 0.78f, 0.98f);

        _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, richText = true };
        _labelStyle.normal.textColor = new Color(0.90f, 0.95f, 1.0f);

        _centerLabelStyle = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleCenter };

        _mutedStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, wordWrap = true, richText = true };
        _mutedStyle.normal.textColor = new Color(0.60f, 0.72f, 0.86f);

        _centerMutedStyle = new GUIStyle(_mutedStyle) { alignment = TextAnchor.MiddleCenter };

        _badgeStyle = new GUIStyle(GUI.skin.box) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(8, 8, 4, 4) };
        _badgeStyle.normal.background = _cardTex;
        _badgeStyle.normal.textColor = new Color(0.36f, 0.94f, 1.0f);

        _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold, fixedHeight = 28 };
        _buttonStyle.normal.background = _btnTex;
        _buttonStyle.hover.background = _btnHoverTex;
        _buttonStyle.active.background = _accentBtnTex;
        _buttonStyle.normal.textColor = new Color(0.92f, 0.97f, 1.0f);
        _buttonStyle.hover.textColor = Color.white;

        _accentButtonStyle = new GUIStyle(_buttonStyle);
        _accentButtonStyle.normal.background = _accentBtnTex;
        _accentButtonStyle.normal.textColor = Color.white;

        _dangerButtonStyle = new GUIStyle(_buttonStyle);
        _dangerButtonStyle.normal.background = _dangerBtnTex;
        _dangerButtonStyle.normal.textColor = Color.white;

        _fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 12, alignment = TextAnchor.MiddleLeft, fixedHeight = 26, padding = new RectOffset(8, 8, 3, 3) };
        _fieldStyle.normal.background = _fieldTex;
        _fieldStyle.focused.background = _btnHoverTex;
        _fieldStyle.normal.textColor = Color.white;
        _fieldStyle.focused.textColor = Color.white;

        _scoreNumStyle = new GUIStyle(GUI.skin.label) { fontSize = 25, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _scoreNumStyle.normal.textColor = Color.white;

        _scoreSideStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

        _bannerStyle = new GUIStyle(GUI.skin.box) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _bannerStyle.normal.background = _bannerTex;
        _bannerStyle.normal.textColor = new Color(1.0f, 0.88f, 0.35f);

        _alertTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _alertTitleStyle.normal.textColor = Color.white;

        _legendStyle = new GUIStyle(GUI.skin.box) { fontSize = 10, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(10, 10, 4, 4) };
        _legendStyle.normal.background = _pillTex;
        _legendStyle.normal.textColor = new Color(0.76f, 0.88f, 0.98f);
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
        bool connected = serverOn || clientOn;
        bool isHost = serverOn && clientOn;

        IsOnMainMenu = !connected && !HostLeftBanner;
        BlocksGameplayInput = !connected || _pauseOpen || HostLeftBanner;
        PointerOverUi = BlocksGameplayInput;

        if (HostLeftBanner)
        {
            DrawHostLeftModal();
        }
        else if (!connected)
        {
            DrawMainMenu();
        }
        else
        {
            DrawInGameHud(serverOn, clientOn, isHost);
            if (_pauseOpen)
                DrawPauseMenu(serverOn, clientOn, isHost);
        }

        string focused = GUI.GetNameOfFocusedControl();
        EditingInput = focused == "EchoIpField" || focused == "EchoPortField" || focused == "EchoRelayField";
    }

    private void DrawMainMenu()
    {
        // Soft translucent dark scrim so the live 3D arena & ambient sonar rings glow behind the menu
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _scrimTex);

        float w = EchoMode.DedicatedOnly ? 490f : 650f;
        float h = _showHowToPlay ? 455f : (EchoMode.DedicatedOnly ? 405f : 445f);
        Rect rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

        GUI.Box(rect, GUIContent.none, _modalStyle);
        DrawAccentTopLine(rect, new Color(0.22f, 0.92f, 1.0f));

        GUILayout.BeginArea(new Rect(rect.x + 22, rect.y + 18, rect.width - 44, rect.height - 32));

        GUILayout.Label("E C H O  //  S O N A R   H U N T", _heroTitleStyle);
        GUILayout.Label("IN THE DARK, SOUND IS SIGHT.", _heroSubStyle);
        GUILayout.Space(6);
        GUILayout.Label(
            EchoMode.DedicatedOnly
                ? "PART A  ·  DEDICATED SERVER EDITION  (30 Hz AUTHORITATIVE)"
                : "PART B  ·  LISTEN SERVER + UNITY RELAY EDITION  (30 Hz)",
            _badgeStyle
        );
        GUILayout.Space(12);

        if (_showHowToPlay)
        {
            DrawHowToPlayCard();
        }
        else
        {
            ushort port = ushort.TryParse(_portText, out ushort p) ? p : (ushort)7770;
            GUILayout.BeginHorizontal();

            // Left column: Direct IP / LAN
            GUILayout.BeginVertical(_cardStyle, GUILayout.ExpandWidth(true), GUILayout.Height(198));
            GUILayout.Label(EchoMode.DedicatedOnly ? "DEDICATED SERVER CONNECTION" : "DIRECT LAN / IP PLAY", _subHeaderStyle);
            GUILayout.Label(
                EchoMode.DedicatedOnly
                    ? "Enter the running headless server IP & port."
                    : "Host locally or join a host on your network.",
                _mutedStyle
            );
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUILayout.Label("IP", _mutedStyle, GUILayout.Width(20));
            GUI.SetNextControlName("EchoIpField");
            _address = GUILayout.TextField(_address, _fieldStyle);
            GUILayout.Label("Port", _mutedStyle, GUILayout.Width(30));
            GUI.SetNextControlName("EchoPortField");
            _portText = GUILayout.TextField(_portText, _fieldStyle, GUILayout.Width(62));
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            if (!EchoMode.DedicatedOnly)
            {
                if (GUILayout.Button("START HOST  (Server + Player)", _accentButtonStyle, GUILayout.Height(32)))
                {
                    HostLeftBanner = false;
                    EchoBootstrap.ConfigureDirect(_manager, "127.0.0.1", port, "0.0.0.0");
                    _manager.ServerManager.StartConnection();
                    _manager.ClientManager.StartConnection();
                }
                GUILayout.Space(6);
            }
            if (GUILayout.Button("JOIN SERVER BY IP", EchoMode.DedicatedOnly ? _accentButtonStyle : _buttonStyle, GUILayout.Height(32)))
            {
                HostLeftBanner = false;
                EchoBootstrap.ConfigureDirect(_manager, _address.Trim(), port, string.Empty);
                _manager.ClientManager.StartConnection();
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();

            if (!EchoMode.DedicatedOnly)
            {
                GUILayout.Space(12);
                // Right column: Unity Relay (+5 Bonus)
                GUILayout.BeginVertical(_cardStyle, GUILayout.ExpandWidth(true), GUILayout.Height(198));
                GUILayout.Label("UNITY RELAY  (INTERNET BONUS +5)", _subHeaderStyle);
                GUILayout.Label("Connect across any router using a 6-letter join code — no IP needed.", _mutedStyle);
                GUILayout.Space(8);

                GUI.enabled = !_relayBusy;
                if (GUILayout.Button("HOST VIA UNITY RELAY", _accentButtonStyle, GUILayout.Height(32)))
                    StartRelayHost();

                GUILayout.Space(10);
                GUILayout.Label("HAVE A JOIN CODE?", _mutedStyle);
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("EchoRelayField");
                _relayInput = GUILayout.TextField(_relayInput, _fieldStyle).ToUpperInvariant();
                if (GUILayout.Button("JOIN RELAY", _buttonStyle, GUILayout.Width(104), GUILayout.Height(28)))
                    JoinRelay(_relayInput);
                GUILayout.EndHorizontal();
                GUI.enabled = true;

                if (!string.IsNullOrEmpty(_relayStatus))
                {
                    GUILayout.Space(4);
                    GUILayout.Label(_relayStatus, _labelStyle);
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndVertical();
            }

            GUILayout.EndHorizontal();
        }

        GUILayout.FlexibleSpace();

        // Bottom Menu Footer Bar
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(_showHowToPlay ? "← BACK TO PLAY" : "HOW TO PLAY", _buttonStyle, GUILayout.Height(30)))
            _showHowToPlay = !_showHowToPlay;
        GUILayout.Space(8);
        if (GUILayout.Button(EchoAudio.Muted ? "AUDIO: MUTED" : "AUDIO: ON", _buttonStyle, GUILayout.Width(125), GUILayout.Height(30)))
            EchoAudio.SetMuted(!EchoAudio.Muted);
        GUILayout.Space(8);
        if (GUILayout.Button("QUIT GAME", _dangerButtonStyle, GUILayout.Width(115), GUILayout.Height(30)))
            QuitGame();
        GUILayout.EndHorizontal();

        GUILayout.Space(4);
        GUILayout.Label("Unity 6000.3.2f1  ·  FishNet 4.7.3R  ·  30 Hz Authoritative Netcode  ·  Press [ESC] In-Game for Tactical Menu", _centerMutedStyle);
        GUILayout.EndArea();
    }

    private void DrawHowToPlayCard()
    {
        GUILayout.BeginVertical(_cardStyle);
        GUILayout.Label("MISSION BRIEFING — ECHO (SONAR HUNT)", _subHeaderStyle);
        GUILayout.Space(4);
        GUILayout.Label("• <color=#3DF2FF><b>STEALTH ARENA:</b></color> You always see your own hunter drone, while your rival stays invisible in darkness behind six cover pillars.", _labelStyle);
        GUILayout.Space(3);
        GUILayout.Label("• <color=#3DF2FF><b>SONAR PULSE [SPACE]:</b></color> Emits an expanding wave (2.0s CD) that lights up cover pillars and locks onto enemies within 12.5u for 2.4s — but briefly exposes your origin too!", _labelStyle);
        GUILayout.Space(3);
        GUILayout.Label("• <color=#FF9E3D><b>PULSE SHOT [LMB / F]:</b></color> Fires a server-simulated plasma bolt (0.6s CD). First hunter to <b>3 hits</b> wins the round.", _labelStyle);
        GUILayout.Space(3);
        GUILayout.Label("• <color=#FFD24C><b>ARCHITECTURE LAB [ESC]:</b></color> Press <b>ESC</b> mid-match for 150 ms RTT simulation, Mitigation toggle, Audio mixer, and Cheat Demo controls (<b>[C]</b> Spam · <b>[X]</b> Speed · <b>[T]</b> Teleport · <b>[G]</b> Score=9).", _labelStyle);
        GUILayout.EndVertical();
    }

    private void DrawInGameHud(bool serverOn, bool clientOn, bool isHost)
    {
        long rtt = (clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
        var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;
        bool simOn = sim != null && sim.GetEnabled() && sim.GetLatency() > 0;
        Vector2 mousePos = Event.current.mousePosition;

        // 1. TOP-LEFT COMPACT TELEMETRY PILL
        float tlH = string.IsNullOrEmpty(ActiveRelayCode) ? 104f : 146f;
        Rect tlRect = new Rect(14f, 12f, 252f, tlH);
        if (tlRect.Contains(mousePos)) PointerOverUi = true;

        GUILayout.BeginArea(tlRect, _pillStyle);
        GUILayout.Label(
            EchoMode.DedicatedOnly ? "PART A · DEDICATED SERVER" : "PART B · LISTEN (+ RELAY)",
            _subHeaderStyle
        );
        string role = isHost ? "<color=#3DF2FF><b>LISTEN HOST</b></color>"
            : serverOn ? "<color=#3DF2FF><b>DEDICATED SERVER</b></color>"
            : EchoPlayer.Local != null
                ? $"<color={(EchoPlayer.Local.Side.Value == 0 ? "#3DF2FF" : EchoPlayer.Local.Side.Value == 1 ? "#FF9E3D" : "#9BB2D1")}><b>CLIENT ({EchoMode.SideName(EchoPlayer.Local.Side.Value)})</b></color>"
                : "<b>CLIENT</b>";
        GUILayout.Label($"Role: {role}   |   Players: <b>{EchoPlayer.All.Count}</b>", _labelStyle);

        string rttColor = isHost || rtt < 60 ? "#3EF5A2" : rtt < 130 ? "#FFD24C" : "#FF5A67";
        string rttStr = isHost ? "0 ms (Host)" : clientOn ? $"{rtt} ms" : "--";
        GUILayout.Label($"RTT: <color={rttColor}><b>{rttStr}</b></color>   |   Tick: <b>30 Hz</b>", _labelStyle);

        if (EchoPlayer.Local != null)
        {
            var lp = EchoPlayer.Local;
            string stealth = lp.IsRevealedNow ? "<color=#FF6B6B><b>PINGED!</b></color>" : "<color=#3EF5A2><b>CLOAKED</b></color>";
            string cCol = lp.RejectedCheats.Value > 0 ? "#FFD24C" : "#8FA6C4";
            GUILayout.Label($"Stealth: {stealth}  |  Refused: <color={cCol}><b>{lp.RejectedCheats.Value}</b></color>", _labelStyle);
        }

        if (!string.IsNullOrEmpty(ActiveRelayCode))
        {
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color=#3DF2FF><b>RELAY CODE: {ActiveRelayCode}</b></color>", _labelStyle);
            if (GUILayout.Button("COPY", _buttonStyle, GUILayout.Width(48), GUILayout.Height(20)))
            {
                GUIUtility.systemCopyBuffer = ActiveRelayCode;
                Flash($"COPIED RELAY CODE: {ActiveRelayCode}");
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndArea();

        // 2. TOP-CENTER ESPORTS BROADCAST SCOREBOARD
        if (EchoGameState.Instance != null)
        {
            var gs = EchoGameState.Instance;
            float sbW = 430f;
            float sbH = 58f;
            Rect sbRect = new Rect((Screen.width - sbW) * 0.5f, 12f, sbW, sbH);
            if (sbRect.Contains(mousePos)) PointerOverUi = true;
            GUI.Box(sbRect, GUIContent.none, _pillStyle);
            DrawAccentTopLine(sbRect, new Color(0.22f, 0.88f, 1.0f));

            _scoreSideStyle.normal.textColor = EchoMode.ColorForSide(0);
            GUI.Label(new Rect(sbRect.x + 12, sbRect.y + 9, 92, 18), "CYAN", _scoreSideStyle);
            DrawScorePips(sbRect.x + 28, sbRect.y + 33, gs.Score0.Value, EchoMode.ColorForSide(0));

            GUI.Label(new Rect(sbRect.x + 125, sbRect.y + 5, 180, 30), $"{gs.Score0.Value}  :  {gs.Score1.Value}", _scoreNumStyle);
            string subLine = gs.WinnerSide.Value >= 0
                ? $"WINNER: {EchoMode.SideName(gs.WinnerSide.Value)}"
                : $"ROUND {gs.RoundNumber.Value}  ·  FIRST TO {EchoMode.HitsToWin}";
            GUI.Label(new Rect(sbRect.x + 115, sbRect.y + 37, 200, 16), subLine, _centerMutedStyle);

            _scoreSideStyle.normal.textColor = EchoMode.ColorForSide(1);
            GUI.Label(new Rect(sbRect.xMax - 104, sbRect.y + 9, 92, 18), "AMBER", _scoreSideStyle);
            DrawScorePips(sbRect.xMax - 88, sbRect.y + 33, gs.Score1.Value, EchoMode.ColorForSide(1));
        }

        // 3. TOP-RIGHT COMPACT QUICK-LAB & ESC MENU BAR
        Rect trRect = new Rect(Screen.width - 266f, 12f, 252f, 70f);
        if (trRect.Contains(mousePos)) PointerOverUi = true;
        GUILayout.BeginArea(trRect, _pillStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("[ESC] MENU", _accentButtonStyle, GUILayout.Height(24)))
            TogglePauseMenu();
        if (GUILayout.Button(simOn ? "150ms: ON" : "150ms: OFF", simOn ? _dangerButtonStyle : _buttonStyle, GUILayout.Height(24)))
            SetSimulatedLatency(simOn ? 0 : 160);
        GUILayout.EndHorizontal();
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(EchoPlayer.MitigationEnabled ? "Mitigation: ON" : "Mitigation: OFF", EchoPlayer.MitigationEnabled ? _accentButtonStyle : _buttonStyle, GUILayout.Height(24)))
        {
            EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
            Flash(EchoPlayer.MitigationEnabled ? "MITIGATION ON (3-Tick Interp + Sonar Cue)" : "MITIGATION OFF (Raw Snapshots)");
        }
        if (GUILayout.Button(EchoAudio.Muted ? "SFX: OFF" : "SFX: ON", _buttonStyle, GUILayout.Width(72), GUILayout.Height(24)))
            EchoAudio.SetMuted(!EchoAudio.Muted);
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        // 4. FLASH TOAST BANNER (below top scoreboard)
        if (Time.unscaledTime < _flashUntil && !string.IsNullOrEmpty(_flashText))
        {
            float bw = 580f;
            Rect banner = new Rect((Screen.width - bw) * 0.5f, 78f, bw, 32f);
            GUI.Box(banner, _flashText, _bannerStyle);
        }

        // 5. BOTTOM-LEFT COMPACT TACTICAL EVENT LOG
        Rect logRect = new Rect(14f, Screen.height - 142f, 305f, 128f);
        if (logRect.Contains(mousePos)) PointerOverUi = true;
        GUILayout.BeginArea(logRect, _pillStyle);
        GUILayout.Label("TACTICAL LOG", _subHeaderStyle);
        for (int i = 0; i < Panels.Count; i++)
        {
            string text = Panels[i]?.Invoke();
            if (!string.IsNullOrEmpty(text)) GUILayout.Label(text, _mutedStyle);
        }
        GUILayout.EndArea();

        // 6. BOTTOM-CENTER ABILITY COOLDOWN BARS + CONTROLS STRIP
        float centerX = Screen.width * 0.5f;
        if (clientOn && EchoPlayer.Local != null && EchoPlayer.Local.Side.Value < 2)
        {
            var lp = EchoPlayer.Local;
            Color sideCol = EchoMode.ColorForSide(lp.Side.Value);
            float barW = 205f;
            float gap = 14f;
            float totalW = barW * 2f + gap;
            float bx = centerX - totalW * 0.5f;
            float by = Screen.height - 92f;

            float sonarFrac = 1f - Mathf.Clamp01(lp.SonarCooldownRemaining / EchoPlayer.SonarCooldown);
            string sonarLabel = lp.SonarCooldownRemaining <= 0.05f ? "[SPACE] SONAR  ·  READY" : $"[SPACE] SONAR  ·  {lp.SonarCooldownRemaining:0.0}s";
            DrawAbilityBar(new Rect(bx, by, barW, 30f), sonarFrac, sonarLabel, sideCol);

            float fireFrac = 1f - Mathf.Clamp01(lp.FireCooldownRemaining / EchoPlayer.FireCooldown);
            string fireLabel = lp.FireCooldownRemaining <= 0.05f ? "[LMB / F] PULSE  ·  READY" : $"[LMB / F] PULSE  ·  {lp.FireCooldownRemaining:0.0}s";
            DrawAbilityBar(new Rect(bx + barW + gap, by, barW, 30f), fireFrac, fireLabel, Color.Lerp(sideCol, Color.white, 0.25f));
        }

        float legW = 590f;
        Rect legendRect = new Rect(centerX - legW * 0.5f, Screen.height - 54f, legW, 34f);
        GUI.Box(legendRect,
            "WASD Move  ·  Mouse Aim  ·  SPACE Sonar  ·  LMB / F Pulse Shot  ·  ESC Tactical Menu\n" +
            "Cheat Demo Hotkeys ->  [C] 12x Spam   ·   [X] 50x Speed   ·   [T] Teleport   ·   [G] Score=9",
            _legendStyle);
    }

    private void DrawPauseMenu(bool serverOn, bool clientOn, bool isHost)
    {
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _scrimTex);

        float w = 510f;
        float h = string.IsNullOrEmpty(ActiveRelayCode) ? 455f : 500f;
        Rect rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

        GUI.Box(rect, GUIContent.none, _modalStyle);
        DrawAccentTopLine(rect, new Color(0.22f, 0.92f, 1.0f));

        long rtt = (clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
        var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;
        bool simOn = sim != null && sim.GetEnabled() && sim.GetLatency() > 0;

        GUILayout.BeginArea(new Rect(rect.x + 20, rect.y + 16, rect.width - 40, rect.height - 28));
        GUILayout.Label("TACTICAL PAUSE MENU", _heroTitleStyle);
        string modeStr = EchoMode.DedicatedOnly ? "PART A · DEDICATED SERVER" : "PART B · LISTEN SERVER (+ RELAY)";
        string rttStr = isHost ? "0 ms (Host)" : $"{rtt} ms";
        GUILayout.Label($"{modeStr}   ·   RTT: {rttStr}   ·   Players: {EchoPlayer.All.Count}", _centerMutedStyle);
        GUILayout.Space(8);

        if (!string.IsNullOrEmpty(ActiveRelayCode))
        {
            GUILayout.BeginHorizontal(_cardStyle);
            GUILayout.Label($"<color=#3DF2FF><b>UNITY RELAY JOIN CODE:  {ActiveRelayCode}</b></color>", _labelStyle);
            if (GUILayout.Button("COPY CODE", _accentButtonStyle, GUILayout.Width(105), GUILayout.Height(24)))
            {
                GUIUtility.systemCopyBuffer = ActiveRelayCode;
                Flash($"COPIED RELAY CODE: {ActiveRelayCode}");
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        // Network Lab & Audio Settings Card
        GUILayout.BeginVertical(_cardStyle);
        GUILayout.Label("NETWORK LAB & AUDIO", _subHeaderStyle);
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(simOn ? "150 ms Latency Sim: ON" : "150 ms Latency Sim: OFF", simOn ? _dangerButtonStyle : _buttonStyle))
            SetSimulatedLatency(simOn ? 0 : 160);
        GUILayout.Space(6);
        if (GUILayout.Button(EchoPlayer.MitigationEnabled ? "Mitigation (Interp): ON" : "Mitigation (Interp): OFF", EchoPlayer.MitigationEnabled ? _accentButtonStyle : _buttonStyle))
        {
            EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
            Flash(EchoPlayer.MitigationEnabled ? "MITIGATION ON (3-Tick Interp + Sonar Cue)" : "MITIGATION OFF (Raw Snapshots)");
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"Audio Volume: {Mathf.RoundToInt(EchoAudio.MasterVolume * 100)}%", _labelStyle, GUILayout.Width(135));
        float newVol = GUILayout.HorizontalSlider(EchoAudio.MasterVolume, 0f, 1f);
        if (Mathf.Abs(newVol - EchoAudio.MasterVolume) > 0.005f)
            EchoAudio.SetMasterVolume(newVol);
        GUILayout.Space(8);
        if (GUILayout.Button(EchoAudio.Muted ? "UNMUTE" : "MUTE", _buttonStyle, GUILayout.Width(76), GUILayout.Height(22)))
            EchoAudio.SetMuted(!EchoAudio.Muted);
        GUILayout.EndHorizontal();
        GUILayout.EndVertical();

        GUILayout.Space(8);
        // Cheat Verification Shortcuts Card
        GUILayout.BeginVertical(_cardStyle);
        GUILayout.Label("AUTHORITY & ANTI-CHEAT TRIGGERS", _subHeaderStyle);
        GUILayout.Label("Trigger cheats directly from here or press C / X / T / G during gameplay.", _mutedStyle);
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("[C] 12x Spam", _buttonStyle)) { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("C"); }
        if (GUILayout.Button("[X] 50x Speed", _buttonStyle)) { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("X"); }
        if (GUILayout.Button("[T] Teleport", _buttonStyle)) { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("T"); }
        if (GUILayout.Button("[G] Score=9", _buttonStyle)) { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("G"); }
        GUILayout.EndHorizontal();
        GUILayout.EndVertical();

        GUILayout.FlexibleSpace();

        // Main Pause Actions
        if (GUILayout.Button("RESUME MATCH  [ESC]", _accentButtonStyle, GUILayout.Height(34)))
            _pauseOpen = false;
        GUILayout.Space(6);

        GUILayout.BeginHorizontal();
        string leaveLabel = isHost ? "STOP HOST (KICKS GUESTS)" : serverOn ? "STOP SERVER" : "DISCONNECT TO MENU";
        if (GUILayout.Button(leaveLabel, _dangerButtonStyle, GUILayout.Height(30)))
            StopAllConnections();
        GUILayout.Space(8);
        if (GUILayout.Button("QUIT GAME", _buttonStyle, GUILayout.Width(120), GUILayout.Height(30)))
            QuitGame();
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    private void DrawHostLeftModal()
    {
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _scrimTex);

        float w = 540f;
        float h = 210f;
        Rect rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

        GUI.Box(rect, GUIContent.none, new GUIStyle(GUI.skin.box) { normal = { background = _alertCardTex } });
        DrawAccentTopLine(rect, new Color(1.0f, 0.30f, 0.34f));

        GUILayout.BeginArea(new Rect(rect.x + 24, rect.y + 22, rect.width - 48, rect.height - 36));
        GUILayout.Label(
            EchoMode.DedicatedOnly ? "DEDICATED SERVER STOPPED" : "HOST LEFT — CONNECTION LOST",
            _alertTitleStyle
        );
        GUILayout.Space(8);
        GUILayout.Label(
            EchoMode.DedicatedOnly
                ? "The dedicated server process stopped or became unreachable. All clients have been disconnected from the arena."
                : "The Listen Server host closed the game. Because the host also ran the server, the match ended for all connected guests.",
            _centerLabelStyle
        );
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("RETURN TO MAIN MENU  [ESC]", _accentButtonStyle, GUILayout.Height(34)))
            HostLeftBanner = false;
        GUILayout.EndArea();
    }

    private void DrawAccentTopLine(Rect rect, Color color)
    {
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, 3f), _whiteTex);
        GUI.color = prev;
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
        GUI.Box(rect, GUIContent.none, _pillStyle);
        Rect inner = new Rect(rect.x + 3f, rect.y + 3f, (rect.width - 6f) * Mathf.Clamp01(fillFrac), rect.height - 6f);
        Color prev = GUI.color;
        GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillFrac >= 0.99f ? 0.52f : 0.26f);
        GUI.DrawTexture(inner, _whiteTex);
        GUI.color = prev;

        var txtStyle = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 11 };
        GUI.Label(rect, label, txtStyle);
    }
}
