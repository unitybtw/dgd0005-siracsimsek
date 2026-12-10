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

    private GUIStyle _boxStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _bannerStyle;
    private GUIStyle _alertStyle;
    private GUIStyle _legendStyle;
    private Texture2D _darkTex;
    private Texture2D _alertTex;

    public static void Flash(string text)
    {
        _flashText = text;
        LastFlash = text;
        _flashUntil = Time.unscaledTime + 2.8f;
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
        if (_boxStyle != null) return;
        _darkTex = MakeTex(new Color(0.04f, 0.06f, 0.11f, 0.88f));
        _alertTex = MakeTex(new Color(0.65f, 0.08f, 0.12f, 0.94f));

        _boxStyle = new GUIStyle(GUI.skin.box);
        _boxStyle.normal.background = _darkTex;
        _boxStyle.padding = new RectOffset(10, 10, 8, 8);

        _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        _titleStyle.normal.textColor = new Color(0.25f, 0.92f, 1f);

        _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        _labelStyle.normal.textColor = new Color(0.86f, 0.91f, 0.98f);

        _bannerStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _bannerStyle.normal.background = _darkTex;
        _bannerStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);

        _alertStyle = new GUIStyle(GUI.skin.box) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        _alertStyle.normal.background = _alertTex;
        _alertStyle.normal.textColor = Color.white;

        _legendStyle = new GUIStyle(GUI.skin.box) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
        _legendStyle.normal.background = _darkTex;
        _legendStyle.normal.textColor = new Color(0.75f, 0.84f, 0.95f);
    }

    private static Texture2D MakeTex(Color col)
    {
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, col);
        tex.Apply();
        return tex;
    }

    private void OnGUI()
    {
        EnsureStyles();
        if (_manager == null) _manager = FindFirstObjectByType<NetworkManager>();

        Rect panelRect = new Rect(12, 12, 325, Screen.height - 24);
        PointerOverUi = panelRect.Contains(Event.current.mousePosition);

        GUILayout.BeginArea(panelRect, _boxStyle);
        GUILayout.Label("ECHO // SONAR HUNT", _titleStyle);
        GUILayout.Label(EchoMode.DedicatedOnly ? "Mode: PART A — DEDICATED SERVER" : "Mode: PART B — LISTEN SERVER (+ RELAY)", _labelStyle);

        bool serverOn = _manager != null && _manager.IsServerStarted;
        bool clientOn = _manager != null && _manager.IsClientStarted;
        bool isHost = serverOn && clientOn;

        string role = isHost ? "LISTEN HOST (Server + Player)"
            : serverOn ? "DEDICATED SERVER (Headless)"
            : clientOn ? (EchoPlayer.Local != null ? $"CLIENT ({EchoMode.SideName(EchoPlayer.Local.Side.Value)})" : "CLIENT (Connected)")
            : "DISCONNECTED";
        GUILayout.Label($"Role: {role}", _labelStyle);

        // Live RTT & Tick readout
        long rtt = (clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
        var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;
        bool simOn = sim != null && sim.GetEnabled() && sim.GetLatency() > 0;
        string rttStr = isHost ? "0 ms (Host)" : clientOn ? $"{rtt} ms" : "--";
        GUILayout.Label($"RTT: {rttStr}   |   Tick: 30 Hz   |   Players: {EchoPlayer.All.Count}", _labelStyle);

        if (EchoPlayer.Local != null)
        {
            var lp = EchoPlayer.Local;
            string pingState = lp.IsRevealedNow ? "PINGED!" : "HIDDEN";
            GUILayout.Label($"Stealth: {pingState} | Sonar CD: {lp.SonarCooldownRemaining:0.0}s | Fire CD: {lp.FireCooldownRemaining:0.0}s", _labelStyle);
            GUILayout.Label($"Server Refused Cheats: {lp.RejectedCheats.Value}", _labelStyle);
        }

        GUILayout.Space(6);

        if (!serverOn && !clientOn)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:", _labelStyle, GUILayout.Width(24));
            GUI.SetNextControlName("EchoIpField");
            _address = GUILayout.TextField(_address, GUILayout.Width(135));
            GUILayout.Label("Port:", _labelStyle, GUILayout.Width(34));
            GUI.SetNextControlName("EchoPortField");
            _portText = GUILayout.TextField(_portText, GUILayout.Width(55));
            GUILayout.EndHorizontal();

            ushort port = ushort.TryParse(_portText, out ushort p) ? p : (ushort)7770;
            GUILayout.BeginHorizontal();
            if (!EchoMode.DedicatedOnly && GUILayout.Button("Start Host"))
            {
                HostLeftBanner = false;
                EchoBootstrap.ConfigureDirect(_manager, "127.0.0.1", port, "0.0.0.0");
                _manager.ServerManager.StartConnection();
                _manager.ClientManager.StartConnection();
            }
            if (GUILayout.Button("Join IP"))
            {
                HostLeftBanner = false;
                EchoBootstrap.ConfigureDirect(_manager, _address.Trim(), port, string.Empty);
                _manager.ClientManager.StartConnection();
            }
            GUILayout.EndHorizontal();

            if (!EchoMode.DedicatedOnly)
            {
                GUILayout.Space(6);
                GUILayout.Label("Unity Relay (Internet Bonus +5):", _labelStyle);
                GUI.enabled = !_relayBusy;
                if (GUILayout.Button("Host via Unity Relay"))
                    StartRelayHost();
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("EchoRelayField");
                _relayInput = GUILayout.TextField(_relayInput, GUILayout.Width(135)).ToUpperInvariant();
                if (GUILayout.Button("Join Relay Code"))
                    JoinRelay(_relayInput);
                GUILayout.EndHorizontal();
                GUI.enabled = true;
            }
        }
        else
        {
            if (!string.IsNullOrEmpty(ActiveRelayCode))
                GUILayout.Label($"RELAY JOIN CODE:  {ActiveRelayCode}", _titleStyle);

            string stopLabel = isHost ? "Stop Host (Disconnects Guests)" : serverOn ? "Stop Server" : "Disconnect";
            if (GUILayout.Button(stopLabel))
                StopAllConnections();
        }

        if (!string.IsNullOrEmpty(_relayStatus))
            GUILayout.Label(_relayStatus, _labelStyle);

        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(simOn ? "150ms Sim: ON" : "150ms Sim: OFF"))
            SetSimulatedLatency(simOn ? 0 : 160);
        if (GUILayout.Button(EchoPlayer.MitigationEnabled ? "Mitigation: ON" : "Mitigation: OFF"))
        {
            EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
            Flash(EchoPlayer.MitigationEnabled ? "MITIGATION ON (Interp=3 + Sonar Cue)" : "MITIGATION OFF (Raw Snapshots)");
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        for (int i = 0; i < Panels.Count; i++)
        {
            string text = Panels[i]?.Invoke();
            if (!string.IsNullOrEmpty(text)) GUILayout.Label(text, _labelStyle);
        }

        GUILayout.EndArea();

        string focused = GUI.GetNameOfFocusedControl();
        EditingInput = focused == "EchoIpField" || focused == "EchoPortField" || focused == "EchoRelayField";

        // Bottom-right controls & cheat keys legend
        Rect legendRect = new Rect(Screen.width - 480, Screen.height - 54, 468, 42);
        GUI.Box(legendRect,
            "WASD: Move  |  Mouse: Aim  |  SPACE: Sonar  |  LMB / F: Pulse Shot\n" +
            "Cheats -> [C] Spam   [X] 50x Speed   [T] Teleport   [G] Score=9",
            _legendStyle);

        if (Time.unscaledTime < _flashUntil && !string.IsNullOrEmpty(_flashText))
        {
            Rect banner = new Rect(350, 14, Screen.width - 364, 38);
            GUI.Box(banner, _flashText, _bannerStyle);
        }

        if (HostLeftBanner)
        {
            Rect alert = new Rect(360, Screen.height * 0.42f, Screen.width - 380, 74);
            GUI.Box(alert, EchoMode.DedicatedOnly ? "DEDICATED SERVER STOPPED\nCONNECTION LOST" : "HOST LEFT — CONNECTION LOST", _alertStyle);
        }
    }
}
