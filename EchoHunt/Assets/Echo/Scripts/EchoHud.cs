using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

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

    [Header("Embedded Studio Typography (Wired by EchoSetup)")]
    public Font FontDisplayBold;
    public Font FontDisplayMedium;
    public Font FontMonoBold;
    public Font FontMonoMedium;

    private static string _flashText = string.Empty;
    private static float _flashUntil;
    private static float _flashStartTime;
    private static Color _flashAccent = new Color(0.20f, 0.90f, 0.78f);

    // Swiss Brutalist Hydrographic Instrument Palette (60-30-10 discipline, zero AI-slop neon blue)
    private static readonly Color ColCarbon = new Color(0.043f, 0.055f, 0.067f, 0.94f);
    private static readonly Color ColSurface = new Color(0.075f, 0.092f, 0.110f, 0.95f);
    private static readonly Color ColField = new Color(0.032f, 0.040f, 0.050f, 0.98f);
    private static readonly Color ColRule = new Color(0.86f, 0.89f, 0.91f, 0.14f);
    private static readonly Color ColRuleStrong = new Color(0.86f, 0.89f, 0.91f, 0.30f);
    private static readonly Color ColAlabaster = new Color(0.925f, 0.918f, 0.894f, 1f);
    private static readonly Color ColSlate = new Color(0.51f, 0.56f, 0.61f, 1f);
    private static readonly Color ColDim = new Color(0.32f, 0.36f, 0.41f, 1f);
    private static readonly Color ColTeal = new Color(0.20f, 0.90f, 0.78f, 1f);
    private static readonly Color ColOrange = new Color(1.00f, 0.44f, 0.16f, 1f);
    private static readonly Color ColCrimson = new Color(0.94f, 0.27f, 0.30f, 1f);
    private static readonly Color ColGold = new Color(0.96f, 0.78f, 0.24f, 1f);
    private static readonly Color ColDarkInk = new Color(0.043f, 0.055f, 0.067f, 1f);

    private NetworkManager _manager;
    private bool _headless;
    private bool _relayBusy;
    private bool _wasClientConnected;
    private bool _userDisconnected;
    private bool _connectingDirect;
    private bool _pauseOpen;
    private Coroutine _botSpawnRoutine;

    // Navigation state
    private int _mainTab = 0;       // 0=Deploy, 1=Briefing, 2=Audio
    private int _playSubTab = 0;    // 0=Online Relay (or Direct on Dedicated), 1=Local LAN, 2=Solo Bot
    private int _pauseTab = 0;      // 0=Netcode Lab, 1=Audio

    // Canvas roots
    private Canvas _canvas;
    private GameObject _mainMenuRoot;
    private GameObject _hudRoot;
    private GameObject _pauseRoot;
    private GameObject _disconnectRoot;

    // Main Menu dynamic refs
    private GameObject _mainPlayPanel;
    private GameObject _mainBriefingPanel;
    private GameObject _mainAudioPanel;
    private GameObject _playOnlineView;
    private GameObject _playLanView;
    private GameObject _playBotView;
    private EchoNavButton[] _mainNavButtons;
    private Button _tabOnlineBtn;
    private Button _tabLanBtn;
    private Button _tabBotBtn;
    private Image _tabOnlineLine;
    private Image _tabLanLine;
    private Image _tabBotLine;
    private InputField _ipField;
    private InputField _portField;
    private InputField _relayCodeField;
    private Text _relayStatusText;
    private Text _directStatusText;
    private Button _relayHostBtn;
    private Button _relayJoinBtn;
    private Slider _mainVolSlider;
    private Text _mainVolLabel;
    private Text _mainMuteLabel;
    private RectTransform _radarSweepRt;
    private Text _radarAzimuthText;
    private Image _liveFeedDot;

    // In-Game HUD dynamic refs
    private Image _rttDot;
    private Text _telemetryLine1;
    private Image _stealthBar;
    private Text _stealthLabel;
    private GameObject _hudRelayChip;
    private Text _hudRelayCodeText;
    private Text _score0Text;
    private Text _score1Text;
    private Text _roundText;
    private Text _amberSideLabel;
    private Image[] _cyanPips;
    private Image[] _amberPips;
    private Image _hudSimBg;
    private Text _hudSimText;
    private Image _hudMitBg;
    private Text _hudMitText;
    private Text _feedText;
    private CanvasGroup _toastGroup;
    private RectTransform _toastRt;
    private Text _toastText;
    private Image _toastLineL;
    private Image _toastLineR;
    private GameObject _abilityDock;
    private Image _sonarSweep;
    private Image _sonarReadyBar;
    private Text _sonarCdText;
    private Image _pulseSweep;
    private Image _pulseReadyBar;
    private Text _pulseCdText;

    // Pause Menu dynamic refs
    private Text _pauseMetaText;
    private GameObject _pauseRelayBox;
    private Text _pauseRelayText;
    private GameObject _pauseLabPanel;
    private GameObject _pauseAudioPanel;
    private EchoNavButton[] _pauseNavButtons;
    private Image _pauseSimBg;
    private Text _pauseSimText;
    private Image _pauseMitBg;
    private Text _pauseMitText;
    private GameObject _pauseBotRow;
    private Image _pauseBotBg;
    private Text _pauseBotText;
    private Text _pauseRefusedText;
    private Slider _pauseVolSlider;
    private Text _pauseVolLabel;
    private Text _pauseMuteLabel;
    private Text _pauseLeaveText;

    // Disconnect modal refs
    private Text _discTitle;
    private Text _discBody;

    public static void Flash(string text)
    {
        _flashText = text;
        LastFlash = text;
        _flashStartTime = Time.unscaledTime;
        _flashUntil = Time.unscaledTime + 2.8f;
        string upper = (text ?? string.Empty).ToUpperInvariant();
        if (upper.Contains("REFUSED") || upper.Contains("HOST LEFT") || upper.Contains("STOPPED"))
            _flashAccent = ColCrimson;
        else if (upper.Contains("AMBER"))
            _flashAccent = ColOrange;
        else if (upper.Contains("CHEAT") || upper.Contains("HACK"))
            _flashAccent = ColGold;
        else
            _flashAccent = ColTeal;
        Debug.Log($"[EchoHud] {text}");
    }

    private void Awake()
    {
        EchoUiArt.RegisterFonts(FontDisplayBold, FontDisplayMedium, FontMonoBold, FontMonoMedium);
    }

    private void Start()
    {
        EchoUiArt.RegisterFonts(FontDisplayBold, FontDisplayMedium, FontMonoBold, FontMonoMedium);
        _manager = FindFirstObjectByType<NetworkManager>();
        if (_manager != null)
            _manager.ClientManager.OnClientConnectionState += OnClientStateChanged;

        _headless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode;
        if (!_headless)
        {
            EnsureEventSystem();
            BuildCanvasHierarchy();
            RefreshMainMenuTabs();
            RefreshPauseTabs();
        }
    }

    private void OnDestroy()
    {
        if (_manager != null)
            _manager.ClientManager.OnClientConnectionState -= OnClientStateChanged;
    }

    private void Update()
    {
        if (_manager == null) _manager = FindFirstObjectByType<NetworkManager>();

        bool serverOn = _manager != null && _manager.IsServerStarted;
        bool clientOn = _manager != null && _manager.IsClientStarted;
        bool connected = serverOn || clientOn;
        bool isHost = serverOn && clientOn;

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (HostLeftBanner) { HostLeftBanner = false; EchoAudio.PlayUiClick(); }
            else if (connected) TogglePauseMenu();
            else if (_mainTab != 0) SetMainTab(0);
        }

        IsOnMainMenu = !connected && !HostLeftBanner;
        BlocksGameplayInput = !connected || _pauseOpen || HostLeftBanner;

        if (_headless || _canvas == null) return;

        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        EditingInput = selected != null && selected.GetComponent<InputField>() != null;
        PointerOverUi = BlocksGameplayInput || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

        _disconnectRoot.SetActive(HostLeftBanner);
        _mainMenuRoot.SetActive(!connected && !HostLeftBanner);
        _hudRoot.SetActive(connected && !_pauseOpen && !HostLeftBanner);
        _pauseRoot.SetActive(connected && _pauseOpen && !HostLeftBanner);

        if (IsOnMainMenu)
            UpdateMainMenuTelemetry();
        if (connected && !HostLeftBanner)
            UpdateInGameHud(serverOn, clientOn, isHost);
        if (connected && _pauseOpen && !HostLeftBanner)
            UpdatePauseMenu(serverOn, clientOn, isHost);
        if (HostLeftBanner)
            UpdateDisconnectCopy();
    }

    private void UpdateMainMenuTelemetry()
    {
        if (_radarSweepRt != null)
        {
            float angle = (Time.unscaledTime * 24f) % 360f;
            _radarSweepRt.localRotation = Quaternion.Euler(0f, 0f, -angle);
            if (_radarAzimuthText != null)
                _radarAzimuthText.text = $"AZM {angle:000.0}°   //   SWEEP 24°/S   //   TICK 33.3 MS";
        }
        if (_liveFeedDot != null)
        {
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.2f));
            _liveFeedDot.color = new Color(ColTeal.r, ColTeal.g, ColTeal.b, pulse);
        }
    }

    public void TogglePauseMenu()
    {
        if (_manager == null || (!_manager.IsServerStarted && !_manager.IsClientStarted)) return;
        _pauseOpen = !_pauseOpen;
        EchoAudio.PlayUiClick();
        if (_pauseOpen) RefreshPauseTabs();
    }

    private void OnClientStateChanged(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            _wasClientConnected = true;
            _userDisconnected = false;
            _connectingDirect = false;
            HostLeftBanner = false;
            _pauseOpen = false;
            if (_directStatusText != null) _directStatusText.text = string.Empty;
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
            else if (_connectingDirect && !_wasClientConnected && !_userDisconnected)
            {
                if (_directStatusText != null) _directStatusText.text = "CONNECTION FAILED — VERIFY ADDRESS, PORT, OR FIREWALL.";
                EchoAudio.PlayCheatRefused();
            }
            _connectingDirect = false;
            _wasClientConnected = false;
        }
    }

    public async void StartRelayHost()
    {
        if (_manager == null || _relayBusy || EchoMode.DedicatedOnly) return;
        _relayBusy = true;
        SetRelayStatus("ALLOCATING UNITY RELAY SESSION...");
        HostLeftBanner = false;
        try
        {
            string code = await EchoRelayLink.HostAsync(_manager, 3);
            ActiveRelayCode = code;
            SetRelayStatus($"SESSION LIVE  //  CODE {code}");
            _pauseOpen = false;
            Flash($"RELAY READY  ·  CODE {code}");
        }
        catch (Exception ex)
        {
            SetRelayStatus($"RELAY ERROR: {ex.Message.ToUpperInvariant()}");
            Debug.LogException(ex);
        }
        finally { _relayBusy = false; UpdateRelayInteractable(); }
    }

    public async void JoinRelay(string code)
    {
        if (_manager == null || _relayBusy || EchoMode.DedicatedOnly) return;
        _relayBusy = true;
        SetRelayStatus("CONNECTING VIA UNITY RELAY...");
        HostLeftBanner = false;
        try
        {
            await EchoRelayLink.JoinAsync(_manager, code);
            ActiveRelayCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            SetRelayStatus($"CONNECTED ({ActiveRelayCode})");
            _pauseOpen = false;
            Flash($"CONNECTED  ·  RELAY {ActiveRelayCode}");
        }
        catch (Exception ex)
        {
            SetRelayStatus($"JOIN FAILED: {ex.Message.ToUpperInvariant()}");
            Debug.LogException(ex);
        }
        finally { _relayBusy = false; UpdateRelayInteractable(); }
    }

    private void SetRelayStatus(string msg)
    {
        if (_relayStatusText != null) _relayStatusText.text = msg;
        UpdateRelayInteractable();
    }

    private void UpdateRelayInteractable()
    {
        if (_relayHostBtn != null) _relayHostBtn.interactable = !_relayBusy;
        if (_relayJoinBtn != null) _relayJoinBtn.interactable = !_relayBusy;
    }

    public void SetSimulatedLatency(long ms)
    {
        if (_manager == null) return;
        var sim = _manager.TransportManager.LatencySimulator;
        sim.SetLatency(ms);
        sim.SetEnabled(ms > 0);
        Flash(ms > 0 ? $"LATENCY SIMULATOR  ·  {ms} MS ENABLED" : "LATENCY SIMULATOR  ·  OFF");
    }

    public void StopAllConnections()
    {
        if (_manager == null) return;
        if (_botSpawnRoutine != null) { StopCoroutine(_botSpawnRoutine); _botSpawnRoutine = null; }
        _userDisconnected = true;
        _connectingDirect = false;
        _pauseOpen = false;
        HostLeftBanner = false;
        ActiveRelayCode = string.Empty;
        SetRelayStatus(string.Empty);
        if (_directStatusText != null) _directStatusText.text = string.Empty;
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

    private void StartDirectHost()
    {
        if (_manager == null || EchoMode.DedicatedOnly) return;
        HostLeftBanner = false;
        ushort port = ReadPort();
        EchoBootstrap.ConfigureDirect(_manager, "127.0.0.1", port, "0.0.0.0");
        _manager.ServerManager.StartConnection();
        _manager.ClientManager.StartConnection();
    }

    public void StartSoloVsBot()
    {
        if (_manager == null || EchoMode.DedicatedOnly) return;
        if (_botSpawnRoutine != null) StopCoroutine(_botSpawnRoutine);
        StartDirectHost();
        _botSpawnRoutine = StartCoroutine(SpawnBotWhenHostReady());
    }

    private System.Collections.IEnumerator SpawnBotWhenHostReady()
    {
        float deadline = Time.unscaledTime + 5f;
        while (Time.unscaledTime < deadline && (EchoPlayer.Local == null || !_manager.IsServerStarted))
            yield return null;
        if (_manager != null && _manager.IsServerStarted && !EchoPlayer.HasActiveBot)
        {
            EchoPlayer.ServerSpawnBot(_manager);
            Flash("AI HUNTER DEPLOYED  ·  AMBER [BOT]");
        }
    }

    private void ToggleBot()
    {
        if (_manager == null || !_manager.IsServerStarted) return;
        if (EchoPlayer.HasActiveBot)
        {
            EchoPlayer.ServerDespawnBots();
            Flash("AI BOT REMOVED");
        }
        else
        {
            EchoPlayer.ServerSpawnBot(_manager);
            Flash("AI HUNTER DEPLOYED  ·  AMBER [BOT]");
        }
    }

    private void JoinDirectIp()
    {
        if (_manager == null) return;
        HostLeftBanner = false;
        _userDisconnected = false;
        _connectingDirect = true;
        string ip = _ipField != null ? _ipField.text.Trim() : "127.0.0.1";
        if (string.IsNullOrEmpty(ip)) ip = "127.0.0.1";
        ushort port = ReadPort();
        if (_directStatusText != null) _directStatusText.text = $"CONNECTING TO {ip}:{port}...";
        EchoBootstrap.ConfigureDirect(_manager, ip, port, string.Empty);
        _manager.ClientManager.StartConnection();
    }

    private ushort ReadPort()
    {
        if (_portField != null && ushort.TryParse(_portField.text.Trim(), out ushort p) && p > 0)
            return p;
        return 7770;
    }

    private void CopyRelayCode()
    {
        if (string.IsNullOrEmpty(ActiveRelayCode)) return;
        GUIUtility.systemCopyBuffer = ActiveRelayCode;
        Flash($"JOIN CODE COPIED  ·  {ActiveRelayCode}");
    }

    // =========================================================================
    // CANVAS & UI CONSTRUCTION (SWISS BRUTALIST HYDROGRAPHIC INSTRUMENT)
    // =========================================================================
    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildCanvasHierarchy()
    {
        var canvasGo = new GameObject("EchoUiCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        BuildMainMenu(canvasGo.transform);
        BuildInGameHud(canvasGo.transform);
        BuildPauseMenu(canvasGo.transform);
        BuildDisconnectModal(canvasGo.transform);
    }

    // -------------------------------------------------------------------------
    // 1. MAIN MENU — LEFT ARCHITECTURAL COMMAND SPINE + LIVE RIGHT SONAR SCOPE
    // -------------------------------------------------------------------------
    private void BuildMainMenu(Transform root)
    {
        _mainMenuRoot = MakeRect("MainMenuRoot", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Subtle camera-scope vignette across viewport
        var vig = AddImg(MakeRect("Vignette", _mainMenuRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
            EchoUiArt.Vignette, Color.white, false);
        vig.raycastTarget = false;

        // Soft transition shadow behind left spine
        var fade = AddImg(MakeRect("SpineShadow", _mainMenuRoot.transform, new Vector2(0f, 0f), new Vector2(0.54f, 1f), Vector2.zero, Vector2.zero),
            EchoUiArt.LeftFade, new Color(0.03f, 0.038f, 0.048f, 0.80f), false);
        fade.raycastTarget = false;

        // ---- RIGHT OPEN VIEWPORT: DIEGETIC HYDROGRAPHIC SONAR SCOPE ----
        var scopeArea = MakeRect("RightScopeViewport", _mainMenuRoot.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(468f, 0f), Vector2.zero);

        // Subtle outer corner brackets framing the live 3D arena
        var scopeBrackets = AddImg(MakeRect("ScopeBrackets", scopeArea.transform, Vector2.zero, Vector2.one, new Vector2(28f, 24f), new Vector2(-28f, -24f)),
            EchoUiArt.CornerBrackets, new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.20f), true);
        scopeBrackets.raycastTarget = false;

        // Rotating sonar dial + sweep centered in the right open viewport
        var dialGo = MakeRect("SonarDial", scopeArea.transform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(-235f, -235f), new Vector2(235f, 235f));
        var dialImg = AddImg(dialGo, EchoUiArt.RadarDial, new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.14f), false);
        dialImg.raycastTarget = false;

        var sweepGo = MakeRect("SonarSweep", dialGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var sweepImg = AddImg(sweepGo, EchoUiArt.RadarSweep, new Color(ColTeal.r, ColTeal.g, ColTeal.b, 0.24f), false);
        sweepImg.raycastTarget = false;
        _radarSweepRt = sweepGo.GetComponent<RectTransform>();

        // Top-right live chamber feed telemetry
        var feedTop = MakeRect("LiveFeedHeader", scopeArea.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -54f), new Vector2(-42f, -34f));
        _liveFeedDot = AddImg(MakeRect("Dot", feedTop.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, -4f), new Vector2(0f, 4f)),
            EchoUiArt.Circle, ColTeal, false);
        _liveFeedDot.raycastTarget = false;
        MakeText("FeedTag", feedTop.transform, "CHAMBER 04  //  LIVE ACOUSTIC FEED", 11, EchoUiArt.MonoMedium,
            new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.65f), TextAnchor.MiddleRight,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16f, 0f));

        // Bottom-left of right viewport: 3D craft callouts
        var unitTag = MakeRect("UnitCallout", scopeArea.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 36f), new Vector2(410f, 74f));
        AddImg(MakeRect("CyanBar", unitTag.transform, new Vector2(0f, 0.65f), new Vector2(0f, 0.65f), new Vector2(0f, -4f), new Vector2(12f, 4f)), EchoUiArt.Solid, ColTeal, false).raycastTarget = false;
        MakeText("CyanUnit", unitTag.transform, "UNIT 01  INTERCEPTOR", 11, EchoUiArt.MonoBold,
            new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.78f), TextAnchor.MiddleLeft,
            new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(20f, 0f), Vector2.zero);
        AddImg(MakeRect("AmberBar", unitTag.transform, new Vector2(0f, 0.22f), new Vector2(0f, 0.22f), new Vector2(0f, -4f), new Vector2(12f, 4f)), EchoUiArt.Solid, ColOrange, false).raycastTarget = false;
        MakeText("AmberUnit", unitTag.transform, "UNIT 02  VANGUARD STRIKER", 11, EchoUiArt.MonoBold,
            new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.78f), TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0.50f), new Vector2(20f, 0f), Vector2.zero);

        // Bottom-right azimuth / tick telemetry
        _radarAzimuthText = MakeText("AzimuthReadout", scopeArea.transform, "AZM 000.0°   //   SWEEP 24°/S   //   TICK 33.3 MS",
            11, EchoUiArt.MonoMedium, new Color(ColSlate.r, ColSlate.g, ColSlate.b, 0.85f), TextAnchor.LowerRight,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-420f, 36f), new Vector2(-42f, 58f));

        // ---- LEFT ARCHITECTURAL COMMAND SPINE (468px FULL HEIGHT) ----
        var spine = MakeRect("LeftCommandSpine", _mainMenuRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(468f, 0f));
        AddImg(spine, EchoUiArt.Solid, ColCarbon, false);
        // 1px vertical structural titanium rule separating spine from live viewport
        AddImg(MakeRect("SpineBorder", spine.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 0f), Vector2.zero),
            EchoUiArt.Solid, ColRuleStrong, false).raycastTarget = false;
        // Top-right and bottom-right signal calibration ticks on the spine edge
        AddImg(MakeRect("SpineTickTop", spine.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-3f, -54f), new Vector2(0f, -26f)),
            EchoUiArt.Solid, ColOrange, false).raycastTarget = false;
        AddImg(MakeRect("SpineTickBot", spine.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-3f, 26f), new Vector2(0f, 54f)),
            EchoUiArt.Solid, ColTeal, false).raycastTarget = false;

        // Top metadata bar inside spine
        MakeText("SectorStamp", spine.transform, "DGD0005  //  TACTICAL ACOUSTIC DUEL", 11, EchoUiArt.MonoMedium,
            ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -50f), new Vector2(-36f, -28f));

        // Wordmark: ECHO + signal orange rule + SONAR HUNT
        MakeText("TitleWordmark", spine.transform, "E C H O", 56, EchoUiArt.DisplayBold,
            ColAlabaster, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(34f, -124f), new Vector2(-36f, -52f));

        AddImg(MakeRect("TitleAccent", spine.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -134f), new Vector2(82f, -131f)),
            EchoUiArt.Solid, ColOrange, false).raycastTarget = false;
        MakeText("SubTitle", spine.transform, "SONAR HUNT", 14, EchoUiArt.MonoBold,
            ColOrange, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(92f, -144f), new Vector2(-36f, -121f));

        MakeText("Tagline", spine.transform, "In total darkness, sound is sight.", 13, EchoUiArt.DisplayMedium,
            ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -172f), new Vector2(-36f, -148f));

        // Horizontal Swiss navigation rail (01 DEPLOY | 02 BRIEFING | 03 AUDIO | QUIT)
        AddImg(MakeRect("NavRuleTop", spine.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -192f), new Vector2(-36f, -191f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        AddImg(MakeRect("NavRuleBot", spine.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -234f), new Vector2(-36f, -233f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;

        var navRow = MakeRect("MainNavRow", spine.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -233f), new Vector2(-36f, -192f));
        _mainNavButtons = new EchoNavButton[4];
        _mainNavButtons[0] = MakeEditorialTab(navRow.transform, "01", "DEPLOY",   0.00f, 0.27f, () => SetMainTab(0));
        _mainNavButtons[1] = MakeEditorialTab(navRow.transform, "02", "BRIEFING", 0.27f, 0.56f, () => SetMainTab(1));
        _mainNavButtons[2] = MakeEditorialTab(navRow.transform, "03", "AUDIO",    0.56f, 0.80f, () => SetMainTab(2));
        _mainNavButtons[3] = MakeEditorialTab(navRow.transform, "",   "EXIT",     0.80f, 1.00f, QuitGame, isDanger: true);

        // Integrated contextual workspace inside the Left Spine (zero floating modal!)
        var workspace = MakeRect("SpineWorkspace", spine.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(36f, 68f), new Vector2(-36f, -248f));

        BuildMainPlayDrawer(workspace.transform);
        BuildMainBriefingDrawer(workspace.transform);
        BuildMainAudioDrawer(workspace.transform);

        // Footer architectural build stamp
        AddImg(MakeRect("FooterRule", spine.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(36f, 54f), new Vector2(-36f, 55f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        string modeFooter = EchoMode.DedicatedOnly
            ? "ARCH  //  DEDICATED SERVER  ·  30 HZ"
            : "ARCH  //  LISTEN HOST + UNITY RELAY  ·  30 HZ";
        MakeText("FooterMode", spine.transform, modeFooter, 11, EchoUiArt.MonoMedium,
            ColDim, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(36f, 24f), new Vector2(-36f, 46f));
    }

    private void BuildMainPlayDrawer(Transform parent)
    {
        _mainPlayPanel = MakeRect("PlayDrawer", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        if (!EchoMode.DedicatedOnly)
        {
            // Clean 3-column mode selector bar with crisp underline indicator
            var subRow = MakeRect("SubTabs", _mainPlayPanel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -38f), Vector2.zero);
            AddImg(MakeRect("SubRule", subRow.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f)),
                EchoUiArt.Solid, ColRule, false).raycastTarget = false;
            (_tabOnlineBtn, _tabOnlineLine) = MakeSubTabButton(subRow.transform, "ONLINE RELAY", 0.00f, 0.35f, () => SetPlaySubTab(0));
            (_tabLanBtn, _tabLanLine)       = MakeSubTabButton(subRow.transform, "LOCAL / LAN",  0.35f, 0.68f, () => SetPlaySubTab(1));
            (_tabBotBtn, _tabBotLine)       = MakeSubTabButton(subRow.transform, "SOLO BOT",     0.68f, 1.00f, () => SetPlaySubTab(2));

            // ---- VIEW 0: ONLINE UNITY RELAY ----
            _playOnlineView = MakeRect("OnlineView", _mainPlayPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -54f));

            MakeText("OnlineHint", _playOnlineView.transform,
                "Host or join over any internet connection with a 6-character Unity Relay allocation code.",
                13, EchoUiArt.DisplayMedium, ColSlate, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -44f), Vector2.zero);

            _relayHostBtn = MakePrimaryCtaButton(_playOnlineView.transform, "HOST ONLINE MATCH", "CREATE RELAY CODE",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -118f), new Vector2(0f, -60f), StartRelayHost);

            // Hairline divider with monospace tag
            var sep = MakeRect("OrSep", _playOnlineView.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -152f), new Vector2(0f, -134f));
            AddImg(MakeRect("L", sep.transform, new Vector2(0f, 0.5f), new Vector2(0.32f, 0.5f), new Vector2(0f, -0.5f), new Vector2(0f, 0.5f)), EchoUiArt.Solid, ColRule, false).raycastTarget = false;
            AddImg(MakeRect("R", sep.transform, new Vector2(0.68f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -0.5f), new Vector2(0f, 0.5f)), EchoUiArt.Solid, ColRule, false).raycastTarget = false;
            MakeText("OrTxt", sep.transform, "JOIN WITH CODE", 11, EchoUiArt.MonoMedium, ColSlate, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _relayCodeField = MakeInputField(_playOnlineView.transform, "6-CHAR CODE", "", 10,
                new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, -206f), new Vector2(-10f, -162f));
            _relayCodeField.onSubmit.AddListener(_ => { if (!_relayBusy) JoinRelay(_relayCodeField.text); });

            _relayJoinBtn = MakeActionButton(_playOnlineView.transform, "JOIN", ColSurface, ColTeal, ColAlabaster,
                new Vector2(0.68f, 1f), new Vector2(1f, 1f), new Vector2(0f, -206f), new Vector2(0f, -162f),
                () => JoinRelay(_relayCodeField != null ? _relayCodeField.text : string.Empty));

            _relayStatusText = MakeText("RelayStatus", _playOnlineView.transform, "", 11, EchoUiArt.MonoMedium,
                ColTeal, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -252f), new Vector2(0f, -218f));

            // Compact bottom quick-deploy strip so Solo Bot is also reachable immediately
            AddImg(MakeRect("QuickRule", _playOnlineView.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 66f), new Vector2(0f, 67f)),
                EchoUiArt.Solid, ColRule, false).raycastTarget = false;
            MakeText("QuickLbl", _playOnlineView.transform, "NEED INSTANT PRACTICE?", 11, EchoUiArt.MonoMedium,
                ColSlate, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.55f, 0f), new Vector2(0f, 14f), new Vector2(0f, 54f));
            MakeActionButton(_playOnlineView.transform, "SOLO VS AI BOT", ColSurface, ColOrange, ColAlabaster,
                new Vector2(0.54f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(0f, 54f), StartSoloVsBot);

            // ---- VIEW 1: LOCAL / LAN / DEDICATED ----
            _playLanView = MakeRect("LanView", _mainPlayPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -54f));
            BuildDirectConnectControls(_playLanView.transform, includeListenHost: true);

            // ---- VIEW 2: SOLO VS STEALTH AI BOT ----
            _playBotView = MakeRect("BotView", _mainPlayPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -54f));

            MakeText("BotTitle", _playBotView.transform, "STEALTH AI TRAINING", 14, EchoUiArt.MonoBold,
                ColOrange, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -22f), Vector2.zero);

            MakeText("BotDesc", _playBotView.transform,
                "Deploy immediately against a fair server-authoritative Amber Vanguard AI. The bot obeys identical acoustic rules — it never sees you while cloaked and investigates only sonar pings within 10.5m hearing range.",
                13, EchoUiArt.DisplayMedium, ColSlate, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -108f), new Vector2(0f, -28f));

            MakePrimaryCtaButton(_playBotView.transform, "DEPLOY VS STEALTH AI", "INSTANT MATCH",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -182f), new Vector2(0f, -124f), StartSoloVsBot);

            // Dossier metrics box
            var specs = MakeRect("BotSpecs", _playBotView.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -284f), new Vector2(0f, -200f));
            AddImg(specs, EchoUiArt.Solid, ColField, false).raycastTarget = false;
            AddBorder(specs.transform, ColRule);
            MakeText("SpecTxt", specs.transform,
                "AI SENSORS    10.5M ACOUSTIC HEARING\nAUTHORITY     100% SERVER-SIMULATED\nHANDOFF       AUTO-DESPAWNS IF P2 JOINS",
                11, EchoUiArt.MonoMedium, ColAlabaster, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(16f, 8f), new Vector2(-16f, -8f));
        }
        else
        {
            _playLanView = MakeRect("DedicatedConnectView", _mainPlayPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            BuildDirectConnectControls(_playLanView.transform, includeListenHost: false);
        }
    }

    private void BuildDirectConnectControls(Transform parent, bool includeListenHost)
    {
        MakeText("DirHint", parent,
            includeListenHost
                ? "Connect directly over LAN / localhost UDP or host a local Listen Server."
                : "Dedicated Architecture: connect to a running headless server (UDP 7770).",
            13, EchoUiArt.DisplayMedium, ColSlate, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -44f), Vector2.zero);

        MakeText("IpLbl", parent, "SERVER ADDRESS", 11, EchoUiArt.MonoMedium, ColSlate, TextAnchor.LowerLeft,
            new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, -72f), new Vector2(0f, -52f));
        MakeText("PortLbl", parent, "PORT", 11, EchoUiArt.MonoMedium, ColSlate, TextAnchor.LowerLeft,
            new Vector2(0.70f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), new Vector2(0f, -52f));

        _ipField = MakeInputField(parent, "127.0.0.1", "127.0.0.1", 40,
            new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, -120f), new Vector2(-8f, -76f));
        _ipField.onSubmit.AddListener(_ => JoinDirectIp());

        _portField = MakeInputField(parent, "7770", "7770", 6,
            new Vector2(0.70f, 1f), new Vector2(1f, 1f), new Vector2(0f, -120f), new Vector2(0f, -76f));
        _portField.onSubmit.AddListener(_ => JoinDirectIp());

        MakePrimaryCtaButton(parent, "CONNECT TO SERVER", "UDP DIRECT",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -190f), new Vector2(0f, -134f), JoinDirectIp);

        if (includeListenHost)
        {
            MakeActionButton(parent, "HOST LOCAL LAN MATCH", ColSurface, ColRuleStrong, ColAlabaster,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -248f), new Vector2(0f, -204f), StartDirectHost);
        }

        _directStatusText = MakeText("DirectStatus", parent, "", 11, EchoUiArt.MonoMedium,
            ColOrange, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -296f), new Vector2(0f, -258f));
    }

    private void BuildMainBriefingDrawer(Transform parent)
    {
        _mainBriefingPanel = MakeRect("BriefingDrawer", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        MakeBriefingRow(_mainBriefingPanel.transform, "01", "ACOUSTIC STEALTH",
            "Both hunters begin invisible in darkness. Move quietly with WASD and aim with the cursor.", ColTeal, 0f);
        MakeBriefingRow(_mainBriefingPanel.transform, "02", "SONAR PULSE  [SPACE]",
            "Emit a 9.0m acoustic wave revealing targets for 2.2s — but your ping exposes your own position.", ColTeal, -84f);
        MakeBriefingRow(_mainBriefingPanel.transform, "03", "PLASMA RAIL  [LMB / F]",
            "Fire high-velocity server-validated bolts. First hunter to 3 confirmed tags wins the round.", ColOrange, -168f);
        MakeBriefingRow(_mainBriefingPanel.transform, "04", "AUTHORITY & NETCODE LAB  [ESC]",
            "Pause mid-match to toggle 150ms latency simulation, 3-tick smoothing, AI Bot, or [C/X/T/G] cheat proofs.", ColAlabaster, -252f);
    }

    private void MakeBriefingRow(Transform parent, string num, string title, string body, Color accent, float topOffset)
    {
        var row = MakeRect($"Brief_{num}", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, topOffset - 76f), new Vector2(0f, topOffset));
        AddImg(MakeRect("Rule", row.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        MakeText("Num", row.transform, num, 11, EchoUiArt.MonoBold, accent, TextAnchor.UpperLeft,
            new Vector2(0f, 0.58f), new Vector2(0.10f, 1f), new Vector2(0f, 0f), new Vector2(0f, -6f));
        MakeText("T", row.transform, title, 13, EchoUiArt.MonoBold, ColAlabaster, TextAnchor.UpperLeft,
            new Vector2(0.10f, 0.58f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, -6f));
        MakeText("B", row.transform, body, 12, EchoUiArt.DisplayMedium, ColSlate, TextAnchor.UpperLeft,
            new Vector2(0.10f, 0f), new Vector2(1f, 0.62f), new Vector2(0f, 8f), Vector2.zero);
    }

    private void BuildMainAudioDrawer(Transform parent)
    {
        _mainAudioPanel = MakeRect("AudioDrawer", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        BuildAudioSettingsBody(_mainAudioPanel.transform, out _mainVolSlider, out _mainVolLabel, out _mainMuteLabel);
    }

    private void BuildAudioSettingsBody(Transform parent, out Slider sliderOut, out Text volLabelOut, out Text muteLabelOut)
    {
        MakeText("VolHead", parent, "MASTER AUDIO GAIN", 11, EchoUiArt.MonoBold, ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(0.70f, 1f), new Vector2(0f, -26f), Vector2.zero);
        volLabelOut = MakeText("VolPct", parent, "85%", 13, EchoUiArt.MonoBold, ColTeal, TextAnchor.MiddleRight,
            new Vector2(0.70f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f), Vector2.zero);

        sliderOut = MakeSlider(parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -62f), new Vector2(0f, -34f));
        sliderOut.value = EchoAudio.MasterVolume;
        sliderOut.onValueChanged.AddListener(v => { EchoAudio.SetMasterVolume(v); SyncAudioControls(); });

        AddImg(MakeRect("Sep1", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -84f), new Vector2(0f, -83f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;

        MakeText("MuteLbl", parent, "AUDIO OUTPUT", 12, EchoUiArt.MonoBold, ColAlabaster, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, -134f), new Vector2(0f, -94f));
        var muteBtn = MakeActionButton(parent, "ACTIVE", ColSurface, ColRuleStrong, ColAlabaster,
            new Vector2(0.64f, 1f), new Vector2(1f, 1f), new Vector2(0f, -132f), new Vector2(0f, -96f),
            () => { EchoAudio.SetMuted(!EchoAudio.Muted); SyncAudioControls(); });
        muteLabelOut = muteBtn.GetComponentInChildren<Text>();

        MakeActionButton(parent, "TEST SONAR PING", ColSurface, ColTeal, ColTeal,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -196f), new Vector2(0f, -154f),
            () => EchoAudio.PlaySonarPing());

        MakeText("CreditNote", parent,
            "AUDIO PIPELINE  //  OPEN-LICENSED CC0 & CC-BY 3.0\nREAL STUDIO RECORDINGS (ZERO SYNTHETIC SLOP)",
            11, EchoUiArt.MonoMedium, ColDim, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -260f), new Vector2(0f, -214f));
    }

    // -------------------------------------------------------------------------
    // 2. IN-GAME HUD — SWISS AEROSPACE INSTRUMENT (5% SAFE ZONE, ZERO CLUTTER)
    // -------------------------------------------------------------------------
    private void BuildInGameHud(Transform root)
    {
        _hudRoot = MakeRect("InGameHudRoot", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Subtle viewport corner calibration brackets (5% safe zone framing)
        var frame = AddImg(MakeRect("SafeBrackets", _hudRoot.transform, Vector2.zero, Vector2.one, new Vector2(22f, 18f), new Vector2(-22f, -18f)),
            EchoUiArt.CornerBrackets, new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.16f), true);
        frame.raycastTarget = false;

        // Soft top readability gradient
        var topFade = AddImg(MakeRect("TopFade", _hudRoot.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -86f), Vector2.zero),
            EchoUiArt.TopFade, new Color(0.03f, 0.038f, 0.048f, 0.85f), false);
        topFade.raycastTarget = false;

        // ---- TOP-LEFT TELEMETRY STRIP ----
        var tl = MakeRect("TopLeft", _hudRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -74f), new Vector2(440f, -24f));
        _rttDot = AddImg(MakeRect("Dot", tl.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -15f), new Vector2(8f, -7f)),
            EchoUiArt.Circle, ColTeal, false);
        _rttDot.raycastTarget = false;
        _telemetryLine1 = MakeText("Tele1", tl.transform, "RTT: 0 MS (HOST)  ·  30 HZ", 12, EchoUiArt.MonoBold,
            ColAlabaster, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.52f), new Vector2(1f, 1f), new Vector2(16f, 0f), Vector2.zero);

        // Crisp stealth status indicator bar + text
        _stealthBar = AddImg(MakeRect("StealthBar", tl.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 6f), new Vector2(14f, 14f)),
            EchoUiArt.Solid, ColSlate, false);
        _stealthBar.raycastTarget = false;
        _stealthLabel = MakeText("StealthTxt", tl.transform, "CLOAKED  ·  2 HUNTERS", 11, EchoUiArt.MonoMedium,
            ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(22f, 0f), Vector2.zero);

        // Compact Relay Code Copy Chip (visible only when Relay session active)
        _hudRelayChip = MakeRect("HudRelayChip", _hudRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -110f), new Vector2(236f, -80f));
        AddImg(_hudRelayChip, EchoUiArt.Solid, ColCarbon, false);
        AddBorder(_hudRelayChip.transform, new Color(ColTeal.r, ColTeal.g, ColTeal.b, 0.50f));
        _hudRelayCodeText = MakeText("CodeTxt", _hudRelayChip.transform, "RELAY  ------", 11, EchoUiArt.MonoBold, ColTeal, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(10f, 0f), Vector2.zero);
        MakeActionButton(_hudRelayChip.transform, "COPY", ColSurface, ColTeal, ColAlabaster,
            new Vector2(0.68f, 0f), new Vector2(1f, 1f), new Vector2(2f, 3f), new Vector2(-3f, -3f), CopyRelayCode, fontSize: 10);
        _hudRelayChip.SetActive(false);

        // ---- TOP-CENTER SWISS SCOREBOARD (NO BULKY BOX!) ----
        var sb = MakeRect("Scoreboard", _hudRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-190f, -76f), new Vector2(190f, -20f));
        AddImg(MakeRect("TopRule", sb.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        AddImg(MakeRect("CyanAccent", sb.transform, new Vector2(0f, 0f), new Vector2(0.36f, 0f), Vector2.zero, new Vector2(0f, 2f)),
            EchoUiArt.Solid, ColTeal, false).raycastTarget = false;
        AddImg(MakeRect("AmberAccent", sb.transform, new Vector2(0.64f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f)),
            EchoUiArt.Solid, ColOrange, false).raycastTarget = false;

        MakeText("CyanTag", sb.transform, "CYAN", 11, EchoUiArt.MonoBold, ColTeal, TextAnchor.UpperLeft,
            new Vector2(0f, 0.50f), new Vector2(0.30f, 1f), new Vector2(2f, 0f), new Vector2(0f, -6f));
        _amberSideLabel = MakeText("AmberTag", sb.transform, "AMBER", 11, EchoUiArt.MonoBold, ColOrange, TextAnchor.UpperRight,
            new Vector2(0.66f, 0.50f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-2f, -6f));

        _score0Text = MakeText("S0", sb.transform, "0", 34, EchoUiArt.DisplayBold, ColAlabaster, TextAnchor.MiddleRight,
            new Vector2(0.24f, 0.08f), new Vector2(0.42f, 0.96f), Vector2.zero, Vector2.zero);
        _roundText = MakeText("Rnd", sb.transform, "RD 01", 11, EchoUiArt.MonoBold, ColSlate, TextAnchor.MiddleCenter,
            new Vector2(0.42f, 0.14f), new Vector2(0.58f, 0.88f), Vector2.zero, Vector2.zero);
        _score1Text = MakeText("S1", sb.transform, "0", 34, EchoUiArt.DisplayBold, ColAlabaster, TextAnchor.MiddleLeft,
            new Vector2(0.58f, 0.08f), new Vector2(0.76f, 0.96f), Vector2.zero, Vector2.zero);

        _cyanPips = new Image[EchoMode.HitsToWin];
        _amberPips = new Image[EchoMode.HitsToWin];
        for (int i = 0; i < EchoMode.HitsToWin; i++)
        {
            _cyanPips[i] = AddImg(MakeRect($"CP_{i}", sb.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(2f + i * 20f, 11f), new Vector2(16f + i * 20f, 16f)), EchoUiArt.Solid, ColRule, false);
            _cyanPips[i].raycastTarget = false;
            _amberPips[i] = AddImg(MakeRect($"AP_{i}", sb.transform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-16f - i * 20f, 11f), new Vector2(-2f - i * 20f, 16f)), EchoUiArt.Solid, ColRule, false);
            _amberPips[i].raycastTarget = false;
        }

        // ---- TOP-RIGHT RAZOR-THIN UTILITY CHIPS ----
        var tr = MakeRect("TopRight", _hudRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-264f, -54f), new Vector2(-36f, -24f));
        var simBtn = MakeChipButton(tr.transform, "150MS", 0.00f, 0.34f, () =>
        {
            if (_manager == null) return;
            SetSimulatedLatency(_manager.TransportManager.LatencySimulator.GetEnabled() ? 0 : 160);
        });
        _hudSimBg = simBtn.GetComponent<Image>();
        _hudSimText = simBtn.GetComponentInChildren<Text>();

        var mitBtn = MakeChipButton(tr.transform, "SMOOTH", 0.36f, 0.72f, () =>
        {
            EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
            Flash(EchoPlayer.MitigationEnabled ? "LATENCY MITIGATION  ·  ON" : "LATENCY MITIGATION  ·  OFF");
        });
        _hudMitBg = mitBtn.GetComponent<Image>();
        _hudMitText = mitBtn.GetComponentInChildren<Text>();

        MakeChipButton(tr.transform, "ESC", 0.74f, 1.00f, TogglePauseMenu);

        // ---- CENTER-TOP TOAST BANNER ----
        var toastGo = MakeRect("ToastBanner", _hudRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-240f, -124f), new Vector2(240f, -88f));
        _toastRt = toastGo.GetComponent<RectTransform>();
        _toastGroup = toastGo.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.blocksRaycasts = false;
        AddImg(toastGo, EchoUiArt.Solid, ColCarbon, false).raycastTarget = false;
        AddBorder(toastGo.transform, ColRule);
        _toastLineL = AddImg(MakeRect("TL", toastGo.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f)), EchoUiArt.Solid, ColTeal, false);
        _toastLineL.raycastTarget = false;
        _toastLineR = AddImg(MakeRect("TR", toastGo.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, 0f), Vector2.zero), EchoUiArt.Solid, ColTeal, false);
        _toastLineR.raycastTarget = false;
        _toastText = MakeText("ToastTxt", toastGo.transform, "", 12, EchoUiArt.MonoBold, ColAlabaster, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f));

        // ---- BOTTOM-CENTER AEROSPACE ABILITY INSTRUMENTS ----
        _abilityDock = MakeRect("AbilityDock", _hudRoot.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 26f), new Vector2(132f, 94f));
        BuildAbilityGauge(_abilityDock.transform, "SONAR", "SPACE", EchoUiArt.SonarIcon, ColTeal, 0f, 124f, out _sonarSweep, out _sonarReadyBar, out _sonarCdText);
        BuildAbilityGauge(_abilityDock.transform, "PULSE", "LMB",   EchoUiArt.PulseIcon, ColOrange, 140f, 264f, out _pulseSweep, out _pulseReadyBar, out _pulseCdText);

        // ---- BOTTOM-LEFT MONOSPACED COMBAT LOG ----
        var feedBox = MakeRect("EventFeed", _hudRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 28f), new Vector2(360f, 108f));
        AddImg(MakeRect("FeedBar", feedBox.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(2f, 0f)),
            EchoUiArt.Solid, new Color(ColTeal.r, ColTeal.g, ColTeal.b, 0.55f), false).raycastTarget = false;
        _feedText = MakeText("FeedTxt", feedBox.transform, "", 11, EchoUiArt.MonoMedium,
            new Color(ColAlabaster.r, ColAlabaster.g, ColAlabaster.b, 0.72f), TextAnchor.LowerLeft,
            Vector2.zero, Vector2.one, new Vector2(10f, 0f), Vector2.zero);
        _feedText.lineSpacing = 1.25f;
    }

    private void BuildAbilityGauge(Transform parent, string label, string keyHint, Sprite icon, Color accent, float xMin, float xMax,
        out Image sweepFill, out Image readyBar, out Text cdText)
    {
        var card = MakeRect($"Gauge_{label}", parent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(xMin, 0f), new Vector2(xMax, 0f));
        AddImg(card, EchoUiArt.Solid, ColCarbon, false).raycastTarget = false;
        AddBorder(card.transform, ColRule);

        // Vertical recharge overlay
        sweepFill = AddImg(MakeRect("Sweep", card.transform, Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f)),
            EchoUiArt.Solid, new Color(0.02f, 0.025f, 0.032f, 0.78f), false);
        sweepFill.type = Image.Type.Filled;
        sweepFill.fillMethod = Image.FillMethod.Vertical;
        sweepFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        sweepFill.fillAmount = 0f;
        sweepFill.raycastTarget = false;

        // Top signal status bar
        readyBar = AddImg(MakeRect("ReadyBar", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero),
            EchoUiArt.Solid, accent, false);
        readyBar.raycastTarget = false;

        // Crisp tactical vector icon on left
        var ic = AddImg(MakeRect("Icon", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, -16f), new Vector2(44f, 16f)),
            icon, ColAlabaster, false);
        ic.raycastTarget = false;

        // Right-aligned title + status + keycap
        MakeText("Lbl", card.transform, label, 12, EchoUiArt.DisplayBold, ColAlabaster, TextAnchor.UpperRight,
            new Vector2(0.38f, 0.50f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-10f, -10f));
        cdText = MakeText("Cd", card.transform, "READY", 11, EchoUiArt.MonoBold, accent, TextAnchor.MiddleRight,
            new Vector2(0.38f, 0.24f), new Vector2(1f, 0.56f), Vector2.zero, new Vector2(-10f, 0f));
        MakeText("Key", card.transform, $"[{keyHint}]", 10, EchoUiArt.MonoMedium, ColSlate, TextAnchor.LowerRight,
            new Vector2(0.38f, 0f), new Vector2(1f, 0.30f), Vector2.zero, new Vector2(-10f, 7f));
    }

    // -------------------------------------------------------------------------
    // 3. ESC PAUSE MENU — LEFT TACTICAL COMMAND BLADE (NO CENTERED MODAL!)
    // -------------------------------------------------------------------------
    private void BuildPauseMenu(Transform root)
    {
        _pauseRoot = MakeRect("PauseRoot", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Subtle battlefield dim on right so live arena remains visible
        AddImg(MakeRect("ArenaDim", _pauseRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
            EchoUiArt.Solid, new Color(0.03f, 0.038f, 0.048f, 0.55f), false);

        // Left-docked full-height frosted obsidian command blade
        var blade = MakeRect("PauseBlade", _pauseRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(476f, 0f));
        AddImg(blade, EchoUiArt.Solid, new Color(ColCarbon.r, ColCarbon.g, ColCarbon.b, 0.97f), false);
        AddImg(MakeRect("BladeRule", blade.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 0f), Vector2.zero),
            EchoUiArt.Solid, ColRuleStrong, false).raycastTarget = false;
        AddImg(MakeRect("BladeTick", blade.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-3f, -54f), new Vector2(0f, -26f)),
            EchoUiArt.Solid, ColTeal, false).raycastTarget = false;

        MakeText("PauseSub", blade.transform, "SESSION ACTIVE  //  30 HZ", 11, EchoUiArt.MonoMedium, ColTeal, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -48f), new Vector2(-36f, -26f));
        MakeText("PauseHead", blade.transform, "PAUSED", 46, EchoUiArt.DisplayBold, ColAlabaster, TextAnchor.UpperLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(34f, -106f), new Vector2(-36f, -48f));
        _pauseMetaText = MakeText("PauseMeta", blade.transform, "LISTEN HOST  ·  0 MS  ·  2 HUNTERS", 11, EchoUiArt.MonoMedium, ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -126f), new Vector2(-36f, -104f));

        // Direct Resume primary CTA
        MakePrimaryCtaButton(blade.transform, "RESUME MATCH", "ESC",
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -184f), new Vector2(-36f, -138f), TogglePauseMenu);

        // Relay Code Strip inside pause blade (only shown when Relay active)
        _pauseRelayBox = MakeRect("PauseRelayStrip", blade.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -228f), new Vector2(-36f, -194f));
        AddImg(_pauseRelayBox, EchoUiArt.Solid, ColField, false);
        AddBorder(_pauseRelayBox.transform, new Color(ColTeal.r, ColTeal.g, ColTeal.b, 0.5f));
        _pauseRelayText = MakeText("PRCode", _pauseRelayBox.transform, "RELAY CODE  //  ------", 12, EchoUiArt.MonoBold, ColTeal, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(0.72f, 1f), new Vector2(12f, 0f), Vector2.zero);
        MakeActionButton(_pauseRelayBox.transform, "COPY", ColSurface, ColTeal, ColAlabaster,
            new Vector2(0.74f, 0f), new Vector2(1f, 1f), new Vector2(0f, 4f), new Vector2(-4f, -4f), CopyRelayCode, fontSize: 10);
        _pauseRelayBox.SetActive(false);

        // Editorial section switcher: 01 NETCODE LAB | 02 AUDIO
        var tabRow = MakeRect("PauseTabs", blade.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -276f), new Vector2(-36f, -238f));
        AddImg(MakeRect("TTop", tabRow.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), Vector2.zero), EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        AddImg(MakeRect("TBot", tabRow.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f)), EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        _pauseNavButtons = new EchoNavButton[2];
        _pauseNavButtons[0] = MakeEditorialTab(tabRow.transform, "01", "NETCODE & AUTHORITY LAB", 0.00f, 0.64f, () => SetPauseTab(0));
        _pauseNavButtons[1] = MakeEditorialTab(tabRow.transform, "02", "AUDIO", 0.64f, 1.00f, () => SetPauseTab(1));

        // Dynamic body area
        var body = MakeRect("PauseBody", blade.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(36f, 88f), new Vector2(-36f, -290f));
        BuildPauseNetcodeLab(body.transform);
        BuildPauseAudioPanel(body.transform);

        // Bottom Disconnect & Quit strip
        AddImg(MakeRect("BotRule", blade.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(36f, 76f), new Vector2(-36f, 77f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;
        var leaveBtn = MakeActionButton(blade.transform, "LEAVE MATCH", ColSurface, ColOrange, ColAlabaster,
            new Vector2(0f, 0f), new Vector2(0.56f, 0f), new Vector2(36f, 24f), new Vector2(-6f, 64f), StopAllConnections, fontSize: 12);
        _pauseLeaveText = leaveBtn.GetComponentInChildren<Text>();
        MakeActionButton(blade.transform, "QUIT", ColSurface, ColCrimson, ColCrimson,
            new Vector2(0.56f, 0f), new Vector2(1f, 0f), new Vector2(6f, 24f), new Vector2(-36f, 64f), QuitGame, fontSize: 12);
    }

    private void BuildPauseNetcodeLab(Transform parent)
    {
        _pauseLabPanel = MakeRect("PauseLab", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        MakeToggleRow(_pauseLabPanel.transform, "150 MS LATENCY SIM", "Artificial RTT injection via UnityTransport.", 0f,
            out _pauseSimBg, out _pauseSimText, () =>
            {
                if (_manager == null) return;
                SetSimulatedLatency(_manager.TransportManager.LatencySimulator.GetEnabled() ? 0 : 160);
            });

        MakeToggleRow(_pauseLabPanel.transform, "LATENCY MITIGATION", "3-tick interpolation + immediate local sonar cue.", -56f,
            out _pauseMitBg, out _pauseMitText, () =>
            {
                EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
                Flash(EchoPlayer.MitigationEnabled ? "LATENCY MITIGATION  ·  ON" : "LATENCY MITIGATION  ·  OFF");
            });

        _pauseBotRow = MakeToggleRow(_pauseLabPanel.transform, "STEALTH AI BOT (AMBER)", "Spawn or despawn fair AI opponent (Host/Server).", -112f,
            out _pauseBotBg, out _pauseBotText, ToggleBot);

        MakeText("CheatHdr", _pauseLabPanel.transform, "SERVER AUTHORITY VERIFICATION TRIGGERS", 10, EchoUiArt.MonoBold,
            ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -194f), new Vector2(0f, -172f));

        MakeActionButton(_pauseLabPanel.transform, "[C] 12X FIRE SPAM", ColField, ColRuleStrong, ColAlabaster,
            new Vector2(0f, 1f), new Vector2(0.49f, 1f), new Vector2(0f, -238f), new Vector2(0f, -200f),
            () => { if (EchoPlayer.Local != null) EchoPlayer.Local.TriggerAction("C"); }, fontSize: 11);
        MakeActionButton(_pauseLabPanel.transform, "[X] 50X SPEED HACK", ColField, ColRuleStrong, ColAlabaster,
            new Vector2(0.51f, 1f), new Vector2(1f, 1f), new Vector2(0f, -238f), new Vector2(0f, -200f),
            () => { if (EchoPlayer.Local != null) EchoPlayer.Local.TriggerAction("X"); }, fontSize: 11);
        MakeActionButton(_pauseLabPanel.transform, "[T] TELEPORT CENTER", ColField, ColRuleStrong, ColAlabaster,
            new Vector2(0f, 1f), new Vector2(0.49f, 1f), new Vector2(0f, -284f), new Vector2(0f, -246f),
            () => { if (EchoPlayer.Local != null) EchoPlayer.Local.TriggerAction("T"); }, fontSize: 11);
        MakeActionButton(_pauseLabPanel.transform, "[G] WRITE SCORE = 9", ColField, ColRuleStrong, ColAlabaster,
            new Vector2(0.51f, 1f), new Vector2(1f, 1f), new Vector2(0f, -284f), new Vector2(0f, -246f),
            () => { if (EchoPlayer.Local != null) EchoPlayer.Local.TriggerAction("G"); }, fontSize: 11);

        _pauseRefusedText = MakeText("RefusedCount", _pauseLabPanel.transform, "SERVER REFUSED CHEATS  //  0",
            11, EchoUiArt.MonoBold, ColSlate, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -322f), new Vector2(0f, -296f));
    }

    private GameObject MakeToggleRow(Transform parent, string title, string sub, float topOffset,
        out Image pillBg, out Text pillText, Action onClick)
    {
        var row = MakeRect($"Row_{title}", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, topOffset - 50f), new Vector2(0f, topOffset));
        AddImg(MakeRect("Rule", row.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f)),
            EchoUiArt.Solid, ColRule, false).raycastTarget = false;

        MakeText("T", row.transform, title, 12, EchoUiArt.MonoBold, ColAlabaster, TextAnchor.UpperLeft,
            new Vector2(0f, 0.45f), new Vector2(0.72f, 1f), new Vector2(0f, 0f), new Vector2(0f, -6f));
        MakeText("S", row.transform, sub, 11, EchoUiArt.DisplayMedium, ColSlate, TextAnchor.LowerLeft,
            new Vector2(0f, 0f), new Vector2(0.72f, 0.55f), new Vector2(0f, 8f), Vector2.zero);

        var btn = MakeActionButton(row.transform, "OFF", ColSurface, ColRuleStrong, ColAlabaster,
            new Vector2(0.74f, 0.16f), new Vector2(1f, 0.84f), Vector2.zero, Vector2.zero, onClick, fontSize: 11);
        pillBg = btn.GetComponent<Image>();
        pillText = btn.GetComponentInChildren<Text>();
        return row;
    }

    private void BuildPauseAudioPanel(Transform parent)
    {
        _pauseAudioPanel = MakeRect("PauseAudio", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        BuildAudioSettingsBody(_pauseAudioPanel.transform, out _pauseVolSlider, out _pauseVolLabel, out _pauseMuteLabel);
    }

    // -------------------------------------------------------------------------
    // 4. DISCONNECT / HOST LEFT OVERLAY
    // -------------------------------------------------------------------------
    private void BuildDisconnectModal(Transform root)
    {
        _disconnectRoot = MakeRect("DisconnectRoot", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        AddImg(MakeRect("Dim", _disconnectRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
            EchoUiArt.Solid, new Color(0.03f, 0.038f, 0.048f, 0.82f), false);

        var box = MakeRect("DiscBox", _disconnectRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240f, -110f), new Vector2(240f, 110f));
        AddImg(box, EchoUiArt.Solid, ColCarbon, false);
        AddBorder(box.transform, ColCrimson);
        AddImg(MakeRect("TopBar", box.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero),
            EchoUiArt.Solid, ColCrimson, false).raycastTarget = false;

        MakeText("Tag", box.transform, "SIGNAL LOST  //  LINK TERMINATED", 11, EchoUiArt.MonoBold, ColCrimson, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -40f), new Vector2(-24f, -18f));
        _discTitle = MakeText("Title", box.transform, "HOST LEFT THE SESSION", 24, EchoUiArt.DisplayBold, ColAlabaster, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -76f), new Vector2(-24f, -42f));
        _discBody = MakeText("Body", box.transform,
            "The Listen Server host closed their game. All networked hunters and round state terminated with the host process.",
            13, EchoUiArt.DisplayMedium, ColSlate, TextAnchor.UpperLeft,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 68f), new Vector2(-24f, -84f));

        MakePrimaryCtaButton(box.transform, "RETURN TO MAIN MENU", "ESC",
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 18f), new Vector2(-24f, 60f),
            () => { HostLeftBanner = false; StopAllConnections(); });
    }

    // =========================================================================
    // RUNTIME STATE UPDATES
    // =========================================================================
    private void UpdateInGameHud(bool serverOn, bool clientOn, bool isHost)
    {
        var gs = EchoGameState.Instance;
        var lp = EchoPlayer.Local;
        long rtt = isHost ? 0 : ((clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0);

        string role = isHost ? "HOST" : (serverOn ? "DEDICATED" : (lp != null ? EchoMode.SideName(lp.Side.Value) : "CLIENT"));
        string arch = EchoMode.DedicatedOnly ? "DEDICATED" : "LISTEN";

        if (_rttDot != null)
            _rttDot.color = rtt < 60 ? ColTeal : rtt < 130 ? ColGold : ColCrimson;
        if (_telemetryLine1 != null)
            _telemetryLine1.text = isHost
                ? $"RTT: 0 MS (HOST)  ·  30 HZ  ·  {arch}"
                : $"RTT: {rtt:00} MS  ·  30 HZ  ·  {arch} ({role})";

        if (_stealthLabel != null && _stealthBar != null)
        {
            bool isSpec = lp != null && lp.Side.Value >= 2;
            bool shielded = lp != null && !isSpec && lp.SyncInvuln.Value;
            bool exposed = lp != null && !isSpec && lp.IsRevealedNow;
            string stealth = isSpec ? "SPECTATING" : (shielded ? "SHIELDED" : (exposed ? "EXPOSED" : "CLOAKED"));
            Color stCol = isSpec ? ColSlate : (shielded ? ColAlabaster : (exposed ? ColOrange : ColTeal));
            _stealthBar.color = stCol;
            _stealthLabel.color = shielded ? ColAlabaster : (exposed ? ColOrange : ColSlate);
            _stealthLabel.text = $"{stealth}  ·  {EchoPlayer.All.Count} HUNTERS";
        }

        bool showRelay = !string.IsNullOrEmpty(ActiveRelayCode);
        if (_hudRelayChip != null) _hudRelayChip.SetActive(showRelay);
        if (showRelay && _hudRelayCodeText != null) _hudRelayCodeText.text = $"RELAY  {ActiveRelayCode}";

        int s0 = gs != null ? gs.Score0.Value : 0;
        int s1 = gs != null ? gs.Score1.Value : 0;
        int rnd = gs != null ? gs.RoundNumber.Value : 1;
        if (_score0Text != null) _score0Text.text = s0.ToString();
        if (_score1Text != null) _score1Text.text = s1.ToString();
        if (_roundText != null) _roundText.text = $"RD {rnd:00}";
        if (_amberSideLabel != null) _amberSideLabel.text = EchoPlayer.HasActiveBot ? "AMBER [AI]" : "AMBER";

        for (int i = 0; i < EchoMode.HitsToWin; i++)
        {
            if (_cyanPips != null && i < _cyanPips.Length) _cyanPips[i].color = i < s0 ? ColTeal : ColRule;
            if (_amberPips != null && i < _amberPips.Length) _amberPips[i].color = i < s1 ? ColOrange : ColRule;
        }

        bool simOn = _manager != null && _manager.TransportManager.LatencySimulator.GetEnabled();
        if (_hudSimBg != null) _hudSimBg.color = simOn ? new Color(ColOrange.r, ColOrange.g, ColOrange.b, 0.25f) : ColCarbon;
        if (_hudSimText != null) _hudSimText.color = simOn ? ColOrange : ColSlate;

        bool mitOn = EchoPlayer.MitigationEnabled;
        if (_hudMitBg != null) _hudMitBg.color = mitOn ? new Color(ColTeal.r, ColTeal.g, ColTeal.b, 0.22f) : ColCarbon;
        if (_hudMitText != null) _hudMitText.color = mitOn ? ColTeal : ColSlate;

        if (_toastGroup != null)
        {
            float rem = _flashUntil - Time.unscaledTime;
            float age = Mathf.Max(0f, Time.unscaledTime - _flashStartTime);
            float inEase = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.16f), 3f);
            float targetAlpha = rem > 0f ? Mathf.Clamp01(rem * 2.5f) * inEase : 0f;
            _toastGroup.alpha = Mathf.MoveTowards(_toastGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 11f);
            if (_toastRt != null && rem > 0f)
            {
                float slideY = Mathf.Lerp(14f, 0f, inEase);
                float popScale = age < 0.18f ? Mathf.Lerp(0.94f, 1f, inEase) : 1f;
                _toastRt.anchoredPosition = new Vector2(0f, -106f + slideY);
                _toastRt.localScale = new Vector3(popScale, popScale, 1f);
            }
            if (_toastText != null && rem > 0f) _toastText.text = _flashText;
            if (_toastLineL != null) _toastLineL.color = _flashAccent;
            if (_toastLineR != null) _toastLineR.color = _flashAccent;
        }

        bool showAbilities = lp != null && lp.Side.Value >= 0 && lp.Side.Value < 2;
        if (_abilityDock != null) _abilityDock.SetActive(showAbilities);
        if (showAbilities)
        {
            float sRem = lp.SonarCooldownRemaining;
            float sFrac = Mathf.Clamp01(sRem / EchoPlayer.SonarCooldown);
            if (_sonarSweep != null) _sonarSweep.fillAmount = sFrac;
            if (_sonarReadyBar != null) _sonarReadyBar.color = sRem <= 0.02f ? ColTeal : ColRule;
            if (_sonarCdText != null)
            {
                _sonarCdText.text = sRem > 0.05f ? $"{sRem:0.0}S" : "READY";
                _sonarCdText.color = sRem > 0.05f ? ColSlate : ColTeal;
            }

            float fRem = lp.FireCooldownRemaining;
            float fFrac = Mathf.Clamp01(fRem / EchoPlayer.FireCooldown);
            if (_pulseSweep != null) _pulseSweep.fillAmount = fFrac;
            if (_pulseReadyBar != null) _pulseReadyBar.color = fRem <= 0.02f ? ColOrange : ColRule;
            if (_pulseCdText != null)
            {
                _pulseCdText.text = fRem > 0.05f ? $"{fRem:0.0}S" : "READY";
                _pulseCdText.color = fRem > 0.05f ? ColSlate : ColOrange;
            }
        }

        if (_feedText != null)
        {
            if (gs == null || gs.Feed.Count == 0)
            {
                _feedText.text = string.Empty;
            }
            else
            {
                int start = Mathf.Max(0, gs.Feed.Count - 3);
                string lines = string.Empty;
                for (int i = start; i < gs.Feed.Count; i++)
                    lines += (i > start ? "\n" : string.Empty) + gs.Feed[i].ToUpperInvariant();
                _feedText.text = lines;
            }
        }
    }

    private void UpdatePauseMenu(bool serverOn, bool clientOn, bool isHost)
    {
        long rtt = isHost ? 0 : ((clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0);
        string role = isHost ? "LISTEN HOST" : (serverOn ? "DEDICATED SERVER" : "CLIENT");
        string rttLabel = isHost ? "RTT: 0 MS (HOST)" : $"RTT: {rtt} MS";
        if (_pauseMetaText != null)
            _pauseMetaText.text = $"{role}  ·  {rttLabel}  ·  {EchoPlayer.All.Count} HUNTERS";

        bool hasRelay = !string.IsNullOrEmpty(ActiveRelayCode);
        if (_pauseRelayBox != null) _pauseRelayBox.SetActive(hasRelay);
        if (hasRelay && _pauseRelayText != null) _pauseRelayText.text = $"RELAY CODE  //  {ActiveRelayCode}";

        if (_pauseLeaveText != null)
            _pauseLeaveText.text = isHost ? "END HOST SESSION" : (serverOn ? "STOP SERVER" : "DISCONNECT");

        bool simOn = _manager != null && _manager.TransportManager.LatencySimulator.GetEnabled();
        if (_pauseSimBg != null) _pauseSimBg.color = simOn ? ColOrange : ColSurface;
        if (_pauseSimText != null) { _pauseSimText.text = simOn ? "160 MS" : "OFF"; _pauseSimText.color = simOn ? ColDarkInk : ColSlate; }

        bool mitOn = EchoPlayer.MitigationEnabled;
        if (_pauseMitBg != null) _pauseMitBg.color = mitOn ? ColTeal : ColSurface;
        if (_pauseMitText != null) { _pauseMitText.text = mitOn ? "ON" : "OFF"; _pauseMitText.color = mitOn ? ColDarkInk : ColSlate; }

        if (_pauseBotRow != null) _pauseBotRow.SetActive(serverOn);
        bool botOn = EchoPlayer.HasActiveBot;
        if (_pauseBotBg != null) _pauseBotBg.color = botOn ? ColOrange : ColSurface;
        if (_pauseBotText != null) { _pauseBotText.text = botOn ? "REMOVE" : "SPAWN"; _pauseBotText.color = botOn ? ColDarkInk : ColAlabaster; }

        int refused = EchoPlayer.Local != null ? EchoPlayer.Local.RejectedCheats.Value : 0;
        if (_pauseRefusedText != null)
        {
            _pauseRefusedText.text = $"SERVER REFUSED CHEATS  //  {refused}";
            _pauseRefusedText.color = refused > 0 ? ColCrimson : ColSlate;
        }
        SyncAudioControls();
    }

    private void UpdateDisconnectCopy()
    {
        if (_discTitle != null)
            _discTitle.text = EchoMode.DedicatedOnly ? "SERVER STOPPED" : "HOST LEFT THE SESSION";
        if (_discBody != null)
            _discBody.text = EchoMode.DedicatedOnly
                ? "The dedicated server process stopped. Start the server again and reconnect from the main menu."
                : "The Listen Server host closed their game. All networked hunters and round state terminated with the host process.";
    }

    private void SetMainTab(int idx)
    {
        _mainTab = idx;
        EchoAudio.PlayUiClick();
        RefreshMainMenuTabs();
    }

    private void SetPlaySubTab(int idx)
    {
        _playSubTab = idx;
        EchoAudio.PlayUiClick();
        RefreshMainMenuTabs();
    }

    private void SetPauseTab(int idx)
    {
        _pauseTab = idx;
        EchoAudio.PlayUiClick();
        RefreshPauseTabs();
    }

    private void RefreshMainMenuTabs()
    {
        if (_mainPlayPanel != null) _mainPlayPanel.SetActive(_mainTab == 0);
        if (_mainBriefingPanel != null) _mainBriefingPanel.SetActive(_mainTab == 1);
        if (_mainAudioPanel != null) _mainAudioPanel.SetActive(_mainTab == 2);

        if (_mainNavButtons != null)
        {
            for (int i = 0; i < _mainNavButtons.Length; i++)
                if (_mainNavButtons[i] != null) _mainNavButtons[i].SetSelected(i == _mainTab);
        }

        if (!EchoMode.DedicatedOnly)
        {
            if (_playOnlineView != null) _playOnlineView.SetActive(_playSubTab == 0);
            if (_playLanView != null) _playLanView.SetActive(_playSubTab == 1);
            if (_playBotView != null) _playBotView.SetActive(_playSubTab == 2);

            StyleSubTab(_tabOnlineBtn, _tabOnlineLine, _playSubTab == 0, ColTeal);
            StyleSubTab(_tabLanBtn, _tabLanLine, _playSubTab == 1, ColAlabaster);
            StyleSubTab(_tabBotBtn, _tabBotLine, _playSubTab == 2, ColOrange);
        }
        SyncAudioControls();
    }

    private void RefreshPauseTabs()
    {
        if (_pauseLabPanel != null) _pauseLabPanel.SetActive(_pauseTab == 0);
        if (_pauseAudioPanel != null) _pauseAudioPanel.SetActive(_pauseTab == 1);
        if (_pauseNavButtons != null)
        {
            for (int i = 0; i < _pauseNavButtons.Length; i++)
                if (_pauseNavButtons[i] != null) _pauseNavButtons[i].SetSelected(i == _pauseTab);
        }
        SyncAudioControls();
    }

    private void SyncAudioControls()
    {
        string pct = $"{Mathf.RoundToInt(EchoAudio.MasterVolume * 100f)}%";
        string muteTxt = EchoAudio.Muted ? "MUTED" : "ACTIVE";
        if (_mainVolSlider != null) _mainVolSlider.SetValueWithoutNotify(EchoAudio.MasterVolume);
        if (_pauseVolSlider != null) _pauseVolSlider.SetValueWithoutNotify(EchoAudio.MasterVolume);
        if (_mainVolLabel != null) _mainVolLabel.text = pct;
        if (_pauseVolLabel != null) _pauseVolLabel.text = pct;
        if (_mainMuteLabel != null) _mainMuteLabel.text = muteTxt;
        if (_pauseMuteLabel != null) _pauseMuteLabel.text = muteTxt;
    }

    private void StyleSubTab(Button btn, Image underline, bool active, Color accent)
    {
        if (btn != null)
        {
            var txt = btn.GetComponentInChildren<Text>();
            if (txt != null) txt.color = active ? ColAlabaster : ColSlate;
        }
        if (underline != null)
            underline.color = active ? accent : Color.clear;
    }

    // =========================================================================
    // UI FACTORY HELPERS (SHARP SWISS GEOMETRY + MECHANICAL AUDIO FEEDBACK)
    // =========================================================================
    private static GameObject MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        return go;
    }

    private static Image AddImg(GameObject go, Sprite sprite, Color color, bool sliced)
    {
        var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        return img;
    }

    private static void AddBorder(Transform parent, Color color)
    {
        var border = AddImg(MakeRect("Border", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
            EchoUiArt.Border1Px, color, true);
        border.raycastTarget = false;
    }

    private static Text MakeText(string name, Transform parent, string content, int size, Font font, Color color,
        TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = MakeRect(name, parent, aMin, aMax, oMin, oMax);
        var t = go.AddComponent<Text>();
        t.text = content;
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private EchoNavButton MakeEditorialTab(Transform parent, string num, string label, float xMin, float xMax, Action onClick, bool isDanger = false)
    {
        var go = MakeRect($"Tab_{label}", parent, new Vector2(xMin, 0f), new Vector2(xMax, 1f), Vector2.zero, Vector2.zero);
        AddImg(go, EchoUiArt.Solid, new Color(1f, 1f, 1f, 0f), false);

        var underline = AddImg(MakeRect("Bar", go.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(-8f, 2f)),
            EchoUiArt.Solid, Color.clear, false);
        underline.raycastTarget = false;

        string display = string.IsNullOrEmpty(num) ? label : $"{num} {label}";
        var txt = MakeText("Lbl", go.transform, display, 11, EchoUiArt.MonoBold,
            isDanger ? ColCrimson : ColSlate, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(0f, 2f), Vector2.zero);

        var nav = go.AddComponent<EchoNavButton>();
        nav.Init(underline, txt, isDanger ? ColCrimson : ColTeal, isDanger ? ColCrimson : ColAlabaster, isDanger ? ColCrimson : ColSlate, onClick);
        return nav;
    }

    private (Button, Image) MakeSubTabButton(Transform parent, string label, float xMin, float xMax, Action onClick)
    {
        var go = MakeRect($"Sub_{label}", parent, new Vector2(xMin, 0f), new Vector2(xMax, 1f), Vector2.zero, Vector2.zero);
        AddImg(go, EchoUiArt.Solid, new Color(0f, 0f, 0f, 0f), false);
        var btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => onClick?.Invoke());
        go.AddComponent<EchoHoverSound>();

        MakeText("Lbl", go.transform, label, 11, EchoUiArt.MonoBold, ColSlate, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(0f, 4f), Vector2.zero);
        var line = AddImg(MakeRect("Line", go.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(-12f, 2f)),
            EchoUiArt.Solid, Color.clear, false);
        line.raycastTarget = false;
        return (btn, line);
    }

    // Iconic Swiss High-Contrast Alabaster Primary CTA (Zero AI-slop neon blue!)
    private Button MakePrimaryCtaButton(Transform parent, string label, string rightTag,
        Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Action onClick)
    {
        var go = MakeRect($"Cta_{label}", parent, aMin, aMax, oMin, oMax);
        var bg = AddImg(go, EchoUiArt.Solid, ColAlabaster, false);
        AddImg(MakeRect("LeftTick", go.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f)),
            EchoUiArt.Solid, ColOrange, false).raycastTarget = false;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        var cb = btn.colors;
        cb.normalColor = ColAlabaster;
        cb.highlightedColor = Color.white;
        cb.pressedColor = ColTeal;
        cb.disabledColor = new Color(0.35f, 0.38f, 0.42f, 0.5f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() => { EchoAudio.PlayUiClick(); onClick?.Invoke(); });
        go.AddComponent<EchoHoverSound>();

        MakeText("Lbl", go.transform, label, 15, EchoUiArt.DisplayBold, ColDarkInk, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-110f, 0f));
        if (!string.IsNullOrEmpty(rightTag))
        {
            MakeText("Tag", go.transform, rightTag, 10, EchoUiArt.MonoBold, new Color(0.24f, 0.28f, 0.33f, 1f), TextAnchor.MiddleRight,
                new Vector2(0.55f, 0f), Vector2.one, Vector2.zero, new Vector2(-14f, 0f));
        }
        return btn;
    }

    private Button MakeActionButton(Transform parent, string label, Color fillColor, Color borderColor, Color textColor,
        Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Action onClick, int fontSize = 12)
    {
        var go = MakeRect($"Btn_{label}", parent, aMin, aMax, oMin, oMax);
        var bg = AddImg(go, EchoUiArt.Solid, fillColor, false);
        var outline = AddImg(MakeRect("Border", go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
            EchoUiArt.Border1Px, borderColor, true);
        outline.raycastTarget = false;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
        cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        cb.fadeDuration = 0.07f;
        btn.colors = cb;
        btn.onClick.AddListener(() => { EchoAudio.PlayUiClick(); onClick?.Invoke(); });
        go.AddComponent<EchoHoverSound>();

        MakeText("Lbl", go.transform, label, fontSize, EchoUiArt.MonoBold, textColor, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
        return btn;
    }

    private Button MakeChipButton(Transform parent, string label, float xMin, float xMax, Action onClick)
    {
        return MakeActionButton(parent, label, ColCarbon, ColRule, ColSlate,
            new Vector2(xMin, 0f), new Vector2(xMax, 1f), Vector2.zero, Vector2.zero, onClick, fontSize: 10);
    }

    private InputField MakeInputField(Transform parent, string placeholder, string initialValue, int charLimit,
        Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = MakeRect($"Input_{placeholder}", parent, aMin, aMax, oMin, oMax);
        AddImg(go, EchoUiArt.Solid, ColField, false);
        AddImg(MakeRect("Border", go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
            EchoUiArt.Border1Px, ColRuleStrong, true).raycastTarget = false;

        var text = MakeText("Text", go.transform, initialValue, 14, EchoUiArt.MonoBold, ColAlabaster, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
        text.supportRichText = false;

        var ph = MakeText("Placeholder", go.transform, placeholder, 12, EchoUiArt.MonoMedium, ColDim, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

        var field = go.AddComponent<InputField>();
        field.textComponent = text;
        field.placeholder = ph;
        field.text = initialValue;
        field.characterLimit = charLimit;
        field.caretColor = ColTeal;
        field.selectionColor = new Color(ColTeal.r, ColTeal.g, ColTeal.b, 0.30f);
        return field;
    }

    private Slider MakeSlider(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = MakeRect("VolSlider", parent, aMin, aMax, oMin, oMax);
        var slider = go.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;

        AddImg(MakeRect("Track", go.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -2f), new Vector2(0f, 2f)),
            EchoUiArt.Solid, ColRule, false);

        var fillArea = MakeRect("FillArea", go.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -2f), new Vector2(0f, 2f));
        var fill = MakeRect("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        AddImg(fill, EchoUiArt.Solid, ColTeal, false);

        var handleArea = MakeRect("HandleArea", go.transform, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
        var handle = MakeRect("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-5f, -10f), new Vector2(5f, 10f));
        var handleImg = AddImg(handle, EchoUiArt.Solid, ColAlabaster, false);

        slider.fillRect = fill.GetComponent<RectTransform>();
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handleImg;
        return slider;
    }
}

public class EchoHoverSound : MonoBehaviour, IPointerEnterHandler
{
    public void OnPointerEnter(PointerEventData eventData) => EchoAudio.PlayUiHover();
}

public class EchoNavButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private Image _underline;
    private Text _label;
    private Color _accent;
    private Color _activeCol;
    private Color _mutedCol;
    private Action _onClick;
    private bool _selected;
    private bool _hovered;

    public void Init(Image underline, Text label, Color accent, Color activeCol, Color mutedCol, Action onClick)
    {
        _underline = underline;
        _label = label;
        _accent = accent;
        _activeCol = activeCol;
        _mutedCol = mutedCol;
        _onClick = onClick;
        ApplyVisual();
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        ApplyVisual();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovered = true;
        EchoAudio.PlayUiHover();
        ApplyVisual();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovered = false;
        ApplyVisual();
    }

    public void OnPointerClick(PointerEventData eventData) => _onClick?.Invoke();

    private void ApplyVisual()
    {
        if (_underline != null)
            _underline.color = _selected ? _accent : (_hovered ? new Color(_accent.r, _accent.g, _accent.b, 0.45f) : Color.clear);
        if (_label != null)
            _label.color = _selected ? _activeCol : (_hovered ? Color.white : _mutedCol);
    }
}
