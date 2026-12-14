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

    private static string _flashText = string.Empty;
    private static float _flashUntil;
    private static Color _flashAccent = new Color(0.24f, 0.90f, 1.0f);

    // Theme Palette (Restrained AAA Stealth Obsidian + Cyan/Amber Accent)
    private static readonly Color ColObsidian = new Color(0.03f, 0.045f, 0.085f, 0.92f);
    private static readonly Color ColDrawerBg = new Color(0.04f, 0.062f, 0.115f, 0.84f);
    private static readonly Color ColSurface = new Color(0.07f, 0.105f, 0.175f, 0.90f);
    private static readonly Color ColFieldBg = new Color(0.025f, 0.038f, 0.072f, 0.96f);
    private static readonly Color ColHairline = new Color(1f, 1f, 1f, 0.13f);
    private static readonly Color ColTextMain = new Color(0.95f, 0.97f, 1.0f, 1f);
    private static readonly Color ColTextMuted = new Color(0.56f, 0.66f, 0.80f, 1f);
    private static readonly Color ColCyan = new Color(0.18f, 0.88f, 1.0f, 1f);
    private static readonly Color ColAmber = new Color(1.0f, 0.58f, 0.16f, 1f);
    private static readonly Color ColGreen = new Color(0.24f, 0.92f, 0.64f, 1f);
    private static readonly Color ColCrimson = new Color(0.96f, 0.28f, 0.34f, 1f);
    private static readonly Color ColGold = new Color(1.0f, 0.82f, 0.28f, 1f);

    private NetworkManager _manager;
    private bool _headless;
    private bool _relayBusy;
    private bool _wasClientConnected;
    private bool _userDisconnected;
    private bool _connectingDirect;
    private bool _pauseOpen;
    private Coroutine _botSpawnRoutine;
    private Text _directStatusText;

    // Navigation state
    private int _mainTab = 0;       // 0=Play, 1=HowToPlay, 2=Settings
    private int _playSubTab = 0;    // 0=Online Relay (Listen) or Direct (Dedicated), 1=Local LAN
    private int _pauseTab = 0;      // 0=Netcode Lab, 1=Audio

    // Canvas roots
    private Canvas _canvas;
    private GameObject _mainMenuRoot;
    private GameObject _hudRoot;
    private GameObject _pauseRoot;
    private GameObject _disconnectRoot;

    // Main Menu dynamic refs
    private GameObject _mainPlayPanel;
    private GameObject _mainHowToPanel;
    private GameObject _mainSettingsPanel;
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
    private Button _relayHostBtn;
    private Button _relayJoinBtn;
    private Slider _mainVolSlider;
    private Text _mainVolLabel;
    private Text _mainMuteLabel;

    // In-Game HUD dynamic refs
    private Image _rttDot;
    private Text _telemetryLine1;
    private Text _telemetryLine2;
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
    private Text _toastText;
    private Image _toastLine;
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
        _flashUntil = Time.unscaledTime + 2.8f;
        string upper = (text ?? string.Empty).ToUpperInvariant();
        if (upper.Contains("REFUSED") || upper.Contains("HOST LEFT") || upper.Contains("STOPPED"))
            _flashAccent = ColCrimson;
        else if (upper.Contains("AMBER"))
            _flashAccent = ColAmber;
        else if (upper.Contains("CHEAT") || upper.Contains("HACK"))
            _flashAccent = ColGold;
        else
            _flashAccent = ColCyan;
        Debug.Log($"[EchoHud] {text}");
    }

    private void Start()
    {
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
            if (HostLeftBanner) HostLeftBanner = false;
            else if (connected) TogglePauseMenu();
            else if (_mainTab != 0) SetMainTab(0);
        }

        IsOnMainMenu = !connected && !HostLeftBanner;
        BlocksGameplayInput = !connected || _pauseOpen || HostLeftBanner;

        if (_headless || _canvas == null) return;

        // Track focused InputField & pointer hover cleanly via Unity EventSystem
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        EditingInput = selected != null && selected.GetComponent<InputField>() != null;
        PointerOverUi = BlocksGameplayInput || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

        // Toggle major screens (hide in-game HUD cleanly while ESC Pause Menu is open!)
        _disconnectRoot.SetActive(HostLeftBanner);
        _mainMenuRoot.SetActive(!connected && !HostLeftBanner);
        _hudRoot.SetActive(connected && !_pauseOpen && !HostLeftBanner);
        _pauseRoot.SetActive(connected && _pauseOpen && !HostLeftBanner);

        if (connected && !HostLeftBanner)
            UpdateInGameHud(serverOn, clientOn, isHost);
        if (connected && _pauseOpen && !HostLeftBanner)
            UpdatePauseMenu(serverOn, clientOn, isHost);
        if (HostLeftBanner)
            UpdateDisconnectCopy();
    }

    public void TogglePauseMenu()
    {
        if (_manager == null || (!_manager.IsServerStarted && !_manager.IsClientStarted)) return;
        _pauseOpen = !_pauseOpen;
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
                if (_directStatusText != null) _directStatusText.text = "Connection failed — check IP, port, or firewall.";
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
        SetRelayStatus("Allocating Unity Relay session...");
        HostLeftBanner = false;
        try
        {
            string code = await EchoRelayLink.HostAsync(_manager, 3);
            ActiveRelayCode = code;
            SetRelayStatus($"Session live — Code: {code}");
            _pauseOpen = false;
            Flash($"RELAY READY  ·  CODE {code}");
        }
        catch (Exception ex)
        {
            SetRelayStatus($"Relay error: {ex.Message}");
            Debug.LogException(ex);
        }
        finally { _relayBusy = false; UpdateRelayInteractable(); }
    }

    public async void JoinRelay(string code)
    {
        if (_manager == null || _relayBusy || EchoMode.DedicatedOnly) return;
        _relayBusy = true;
        SetRelayStatus("Connecting via Unity Relay...");
        HostLeftBanner = false;
        try
        {
            await EchoRelayLink.JoinAsync(_manager, code);
            ActiveRelayCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            SetRelayStatus($"Connected ({ActiveRelayCode})");
            _pauseOpen = false;
            Flash($"CONNECTED  ·  RELAY {ActiveRelayCode}");
        }
        catch (Exception ex)
        {
            SetRelayStatus($"Join failed: {ex.Message}");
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
        if (_directStatusText != null) _directStatusText.text = $"Connecting to {ip}:{port}...";
        EchoBootstrap.ConfigureDirect(_manager, ip, port, string.Empty);
        _manager.ClientManager.StartConnection();
    }

    private ushort ReadPort()
    {
        string raw = _portField != null ? _portField.text.Trim() : "7770";
        return ushort.TryParse(raw, out ushort p) ? p : (ushort)7770;
    }

    private void ToggleLatency150()
    {
        if (_manager == null) return;
        var sim = _manager.TransportManager.LatencySimulator;
        bool on = sim.GetEnabled() && sim.GetLatency() > 0;
        SetSimulatedLatency(on ? 0 : 160);
    }

    private void ToggleMitigation()
    {
        EchoPlayer.SetMitigationAll(!EchoPlayer.MitigationEnabled);
        Flash(EchoPlayer.MitigationEnabled ? "MITIGATION ON  ·  3-TICK INTERP" : "MITIGATION OFF  ·  RAW SNAPSHOTS");
    }

    private void EnsureEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            var go = new GameObject("EventSystem");
            es = go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
        else if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            var old = es.GetComponent<StandaloneInputModule>();
            if (old != null) Destroy(old);
            es.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    // =========================================================================
    //  NATIVE UNITY uGUI CONSTRUCTION (1920x1080 REFERENCE — ZERO OnGUI!)
    // =========================================================================

    private void BuildCanvasHierarchy()
    {
        var canvasGo = new GameObject("EchoUiCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 50;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        _mainMenuRoot = BuildMainMenu(canvasGo.transform);
        _hudRoot = BuildInGameHud(canvasGo.transform);
        _pauseRoot = BuildPauseMenu(canvasGo.transform);
        _disconnectRoot = BuildDisconnectScreen(canvasGo.transform);
    }

    // -------------------------------------------------------------------------
    //  1. ASYMMETRIC EDITORIAL AAA TITLE SCREEN
    // -------------------------------------------------------------------------
    private GameObject BuildMainMenu(Transform parent)
    {
        var root = MakeRect("MainMenu", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Cinematic left-to-right soft gradient scrim (leaves right 3D arena alive and breathing!)
        var scrim = AddImage(root, "Scrim", EchoUiArt.LeftGradient, new Color(0.015f, 0.025f, 0.052f, 1f));
        StretchFull(scrim.rectTransform);

        // Left Editorial Brand & Navigation Column
        var left = MakeRect("LeftRail", root.transform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(110, 0), new Vector2(560, 0));

        MakeText(left.transform, "Kicker", "DGD0005  //  TACTICAL STEALTH DUEL", 14, true, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -148), new Vector2(0, -118));

        MakeText(left.transform, "HeroTitle", "E C H O", 82, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(-4, -242), new Vector2(0, -146));

        var bar = AddImage(left, "AccentRule", EchoUiArt.Solid, ColCyan);
        SetAnchors(bar.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -258), new Vector2(58, -254));

        MakeText(left.transform, "SubTitle", "S O N A R   H U N T", 22, true, ColCyan, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(74, -274), new Vector2(0, -238));

        MakeText(left.transform, "Tagline", "In the dark, sound is sight.", 17, false, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -320), new Vector2(0, -286));

        // 4 Clean Frameless AAA Nav Items
        _mainNavButtons = new EchoNavButton[4];
        _mainNavButtons[0] = MakeEditorialNav(left.transform, "01", "PLAY", -415, () => SetMainTab(0));
        _mainNavButtons[1] = MakeEditorialNav(left.transform, "02", "HOW TO PLAY", -490, () => SetMainTab(1));
        _mainNavButtons[2] = MakeEditorialNav(left.transform, "03", "SETTINGS", -565, () => SetMainTab(2));
        _mainNavButtons[3] = MakeEditorialNav(left.transform, "04", "QUIT", -640, QuitGame, danger: true);

        // Subtle Edition Footer
        string edition = EchoMode.DedicatedOnly
            ? "PART A  ·  DEDICATED SERVER EDITION  ·  30 HZ"
            : "PART B  ·  LISTEN SERVER + UNITY RELAY  ·  30 HZ";
        MakeText(left.transform, "EditionFooter", edition, 13, true, new Color(0.48f, 0.60f, 0.76f, 0.85f), TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 48), new Vector2(0, 74));

        // Right Contextual Drawer (clean, frosted, hairline border — NEVER cramped 2-column form!)
        var drawer = MakeRect("RightDrawer", root.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(615, -245), new Vector2(1155, 225));
        var dBg = AddImage(drawer, "Bg", EchoUiArt.ChamferPanel, ColDrawerBg);
        dBg.type = Image.Type.Sliced;
        StretchFull(dBg.rectTransform);
        var dOut = AddImage(drawer, "Outline", EchoUiArt.ChamferOutline, ColHairline);
        dOut.type = Image.Type.Sliced;
        StretchFull(dOut.rectTransform);
        var dTop = AddImage(drawer, "TopRule", EchoUiArt.Solid, new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.85f));
        SetAnchors(dTop.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -3), new Vector2(148, 0));

        _mainPlayPanel = BuildMainPlayDrawer(drawer.transform);
        _mainHowToPanel = BuildMainHowToDrawer(drawer.transform);
        _mainSettingsPanel = BuildMainSettingsDrawer(drawer.transform);

        return root;
    }

    private GameObject BuildMainPlayDrawer(Transform parent)
    {
        var panel = MakeRect("PlayPanel", parent, Vector2.zero, Vector2.one, new Vector2(36, 32), new Vector2(-36, -32));

        if (!EchoMode.DedicatedOnly)
        {
            // Clean underline tab selector: ONLINE (RELAY) | LOCAL / LAN | SOLO VS BOT
            var tabRow = MakeRect("TabRow", panel.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero);
            (_tabOnlineBtn, _tabOnlineLine) = MakeUnderlineTab(tabRow.transform, "ONLINE (RELAY)", 0f, 0.34f, () => { _playSubTab = 0; RefreshPlaySubTabs(); });
            (_tabLanBtn, _tabLanLine) = MakeUnderlineTab(tabRow.transform, "LOCAL / LAN", 0.34f, 0.67f, () => { _playSubTab = 1; RefreshPlaySubTabs(); });
            (_tabBotBtn, _tabBotLine) = MakeUnderlineTab(tabRow.transform, "SOLO VS BOT", 0.67f, 1.0f, () => { _playSubTab = 2; RefreshPlaySubTabs(); });

            // Sub-view 0: ONLINE UNITY RELAY (+5 Bonus)
            _playOnlineView = MakeRect("OnlineView", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -68));
            MakeText(_playOnlineView.transform, "Desc", "Connect across any router with a 6-character Unity Relay join code.", 15, false, ColTextMuted, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -46), Vector2.zero);

            _relayHostBtn = MakePrimaryButton(_playOnlineView.transform, "HOST ONLINE MATCH", ColCyan, ColObsidian,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -124), new Vector2(0, -66), StartRelayHost);

            MakeDivider(_playOnlineView.transform, "OR JOIN WITH CODE", -166);

            _relayCodeField = MakeInputField(_playOnlineView.transform, "RelayCodeField", "", "ENTER 6-LETTER CODE",
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -252), new Vector2(-156, -200));
            _relayCodeField.characterLimit = 8;
            _relayCodeField.onValueChanged.AddListener(v =>
            {
                string up = (v ?? string.Empty).ToUpperInvariant();
                if (up != v) _relayCodeField.text = up;
            });
            _relayCodeField.onSubmit.AddListener(code => { if (!string.IsNullOrWhiteSpace(code)) JoinRelay(code); });

            _relayJoinBtn = MakeSecondaryButton(_playOnlineView.transform, "JOIN",
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-142, -252), new Vector2(0, -200), () => JoinRelay(_relayCodeField.text));

            _relayStatusText = MakeText(_playOnlineView.transform, "RelayStatus", "", 14, true, ColCyan, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -304), new Vector2(0, -268));

            // Sub-view 1: LOCAL / LAN
            _playLanView = MakeRect("LanView", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -68));
            MakeText(_playLanView.transform, "Desc", "Host a Listen Server on your machine or join a host on the same LAN.", 15, false, ColTextMuted, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -46), Vector2.zero);

            MakePrimaryButton(_playLanView.transform, "START LISTEN HOST", ColCyan, ColObsidian,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -124), new Vector2(0, -66), StartDirectHost);

            MakeDivider(_playLanView.transform, "OR JOIN BY IP ADDRESS", -166);
            BuildIpPortJoinRow(_playLanView.transform, -200, "JOIN");
            _directStatusText = MakeText(_playLanView.transform, "DirectStatus", "", 13, true, ColGold, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -296), new Vector2(0, -262));

            // Sub-view 2: SOLO VS AI STEALTH BOT
            _playBotView = MakeRect("BotView", panel.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -68));
            MakeText(_playBotView.transform, "Desc", "Practice solo against a fair server-authoritative Stealth AI Hunter. The bot patrols cover pillars, pulses sonar to locate you, and fires Pulse Shots when it spots you.", 15, false, ColTextMuted, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -84), Vector2.zero);

            MakePrimaryButton(_playBotView.transform, "DEPLOY SOLO VS AI BOT", ColAmber, ColObsidian,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -162), new Vector2(0, -104), StartSoloVsBot);

            MakeText(_playBotView.transform, "Tip", "If a real player joins your session, the AI bot automatically yields its slot.", 13, false, ColTextMuted, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -212), new Vector2(0, -176));
        }
        else
        {
            // Dedicated Server Edition: single focused deployment panel
            MakeText(panel.transform, "Heading", "DEPLOY TO DEDICATED SERVER", 20, true, ColTextMain, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -36), Vector2.zero);
            MakeText(panel.transform, "Desc", "Enter the IP address and UDP port of your running headless EchoHunt server.", 15, false, ColTextMuted, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -92), new Vector2(0, -44));

            MakeText(panel.transform, "IpLbl", "SERVER ADDRESS", 12, true, ColTextMuted, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(0, -138), new Vector2(0, -116));
            MakeText(panel.transform, "PortLbl", "PORT", 12, true, ColTextMuted, TextAnchor.MiddleLeft,
                new Vector2(0.72f, 1), new Vector2(1, 1), new Vector2(0, -138), new Vector2(0, -116));

            _ipField = MakeInputField(panel.transform, "IpField", "127.0.0.1", "127.0.0.1",
                new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(0, -196), new Vector2(-12, -144));
            _portField = MakeInputField(panel.transform, "PortField", "7770", "7770",
                new Vector2(0.7f, 1), new Vector2(1, 1), new Vector2(0, -196), new Vector2(0, -144));
            _portField.contentType = InputField.ContentType.IntegerNumber;
            _portField.characterLimit = 5;
            _ipField.onSubmit.AddListener(_ => JoinDirectIp());
            _portField.onSubmit.AddListener(_ => JoinDirectIp());

            MakePrimaryButton(panel.transform, "CONNECT TO SERVER", ColCyan, ColObsidian,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -280), new Vector2(0, -220), JoinDirectIp);

            _directStatusText = MakeText(panel.transform, "DirectStatus", "", 13, true, ColGold, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -322), new Vector2(0, -290));

            MakeText(panel.transform, "Tip", "Server CLI:  ./EchoHunt -batchmode -nographics -echoServer", 13, false, ColTextMuted, TextAnchor.MiddleLeft,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 6), new Vector2(0, 34));
        }

        return panel;
    }

    private void BuildIpPortJoinRow(Transform parent, float topY, string btnLabel)
    {
        _ipField = MakeInputField(parent, "IpField", "127.0.0.1", "HOST IP",
            new Vector2(0, 1), new Vector2(0.56f, 1), new Vector2(0, topY - 52), new Vector2(-8, topY));
        _portField = MakeInputField(parent, "PortField", "7770", "7770",
            new Vector2(0.56f, 1), new Vector2(0.76f, 1), new Vector2(0, topY - 52), new Vector2(-8, topY));
        _portField.contentType = InputField.ContentType.IntegerNumber;
        _portField.characterLimit = 5;
        _ipField.onSubmit.AddListener(_ => JoinDirectIp());
        _portField.onSubmit.AddListener(_ => JoinDirectIp());
        MakeSecondaryButton(parent, btnLabel,
            new Vector2(0.76f, 1), new Vector2(1f, 1), new Vector2(0, topY - 52), new Vector2(0, topY), JoinDirectIp);
    }

    private GameObject BuildMainHowToDrawer(Transform parent)
    {
        var panel = MakeRect("HowToPanel", parent, Vector2.zero, Vector2.one, new Vector2(36, 32), new Vector2(-36, -32));
        MakeText(panel.transform, "Title", "MISSION BRIEFING", 20, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), Vector2.zero);

        MakeBriefingRow(panel.transform, EchoUiArt.Circle, ColTextMuted, "01 · MOVE IN DARKNESS",
            "Use WASD to navigate six cover pillars. Your rival cannot see you while cloaked.", -62);
        MakeBriefingRow(panel.transform, EchoUiArt.SonarIcon, ColCyan, "02 · SONAR PULSE  [SPACE]",
            "Illuminates cover & reveals enemies within 9u for 2.2s — while briefly exposing your origin.", -168);
        MakeBriefingRow(panel.transform, EchoUiArt.PulseIcon, ColAmber, "03 · PULSE SHOT  [LMB / F]",
            "Server-simulated plasma bolt (0.6s CD). First hunter to 3 hits wins the round.", -274);

        return panel;
    }

    private void MakeBriefingRow(Transform parent, Sprite icon, Color iconCol, string heading, string body, float topY)
    {
        var row = MakeRect("Row", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, topY - 88), new Vector2(0, topY));
        var iconBox = AddImage(row, "IconBg", EchoUiArt.ChamferPanel, ColSurface);
        iconBox.type = Image.Type.Sliced;
        SetAnchors(iconBox.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -28), new Vector2(56, 28));

        var ic = AddImage(iconBox.gameObject, "Icon", icon, iconCol);
        SetAnchors(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-18, -18), new Vector2(18, 18));

        MakeText(row.transform, "Head", heading, 15, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(74, -34), new Vector2(0, -4));
        MakeText(row.transform, "Body", body, 14, false, ColTextMuted, TextAnchor.UpperLeft,
            new Vector2(0, 0), new Vector2(1, 1), new Vector2(74, 4), new Vector2(0, -34));
    }

    private GameObject BuildMainSettingsDrawer(Transform parent)
    {
        var panel = MakeRect("SettingsPanel", parent, Vector2.zero, Vector2.one, new Vector2(36, 32), new Vector2(-36, -32));
        MakeText(panel.transform, "Title", "AUDIO & PREFERENCES", 20, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), Vector2.zero);

        (_mainVolSlider, _mainVolLabel, _mainMuteLabel) = BuildAudioControls(panel.transform, -70);

        MakeText(panel.transform, "Note", "Network Lab (150 ms RTT simulation, Mitigation toggle & Cheat triggers) is available in-match via [ESC] or the top-right HUD pills.", 14, false, ColTextMuted, TextAnchor.UpperLeft,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 20), new Vector2(0, 96));

        return panel;
    }

    // -------------------------------------------------------------------------
    //  2. MINIMALIST AAA IN-GAME HUD (ZERO CLUTTER, FULL-SCREEN ARENA)
    // -------------------------------------------------------------------------
    private GameObject BuildInGameHud(Transform parent)
    {
        var root = MakeRect("InGameHud", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Subtle top vignette fade for crisp white typography with zero heavy boxes
        var topFade = AddImage(root, "TopFade", EchoUiArt.TopGradient, new Color(0.01f, 0.018f, 0.04f, 0.72f));
        SetAnchors(topFade.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -130), Vector2.zero);
        topFade.raycastTarget = false;

        // TOP-LEFT: Frameless Minimal Telemetry
        var tl = MakeRect("TopLeft", root.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -138), new Vector2(460, -22));
        _rttDot = AddImage(tl, "RttDot", EchoUiArt.Circle, ColGreen);
        SetAnchors(_rttDot.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -22), new Vector2(10, -12));
        _rttDot.raycastTarget = false;

        _telemetryLine1 = MakeText(tl.transform, "Line1", "0 ms  ·  30 HZ  ·  LISTEN HOST", 15, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -32), new Vector2(0, -2));
        _telemetryLine2 = MakeText(tl.transform, "Line2", "CLOAKED  ·  2 PLAYERS", 13, true, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -56), new Vector2(0, -32));

        // Compact Relay Join Code Chip (shown only when Relay is active)
        _hudRelayChip = MakeRect("RelayChip", tl.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -104), new Vector2(256, -66));
        var chipBg = AddImage(_hudRelayChip, "Bg", EchoUiArt.ChamferPanel, new Color(0.03f, 0.08f, 0.14f, 0.88f));
        chipBg.type = Image.Type.Sliced;
        StretchFull(chipBg.rectTransform);
        var chipOut = AddImage(_hudRelayChip, "Out", EchoUiArt.ChamferOutline, new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.55f));
        chipOut.type = Image.Type.Sliced;
        StretchFull(chipOut.rectTransform);
        _hudRelayCodeText = MakeText(_hudRelayChip.transform, "Code", "RELAY  ------", 14, true, ColCyan, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-68, 0));
        MakeMiniPill(_hudRelayChip.transform, "COPY", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-64, -13), new Vector2(-8, 13), () =>
        {
            GUIUtility.systemCopyBuffer = ActiveRelayCode;
            Flash($"COPIED RELAY CODE  ·  {ActiveRelayCode}");
        });

        // TOP-CENTER: Sleek Valorant-style Score Strip
        var sb = MakeRect("Scoreboard", root.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-235, -82), new Vector2(235, -18));
        var sbBg = AddImage(sb, "Bg", EchoUiArt.ChamferPanel, new Color(0.03f, 0.048f, 0.095f, 0.82f));
        sbBg.type = Image.Type.Sliced;
        StretchFull(sbBg.rectTransform);
        var sbOut = AddImage(sb, "Out", EchoUiArt.ChamferOutline, ColHairline);
        sbOut.type = Image.Type.Sliced;
        StretchFull(sbOut.rectTransform);

        MakeText(sb.transform, "CyanLbl", "CYAN", 13, true, ColCyan, TextAnchor.MiddleLeft,
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 4), new Vector2(110, 24));
        _cyanPips = new Image[EchoMode.HitsToWin];
        for (int i = 0; i < EchoMode.HitsToWin; i++)
        {
            var pip = AddImage(sb, $"CyanPip_{i}", EchoUiArt.Solid, new Color(1, 1, 1, 0.16f));
            SetAnchors(pip.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24 + i * 26, -16), new Vector2(44 + i * 26, -10));
            _cyanPips[i] = pip;
        }

        _score0Text = MakeText(sb.transform, "S0", "0", 34, true, ColTextMain, TextAnchor.MiddleRight,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-95, -24), new Vector2(-42, 24));
        _roundText = MakeText(sb.transform, "Rd", "RD 01", 12, true, ColTextMuted, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40, -18), new Vector2(40, 18));
        _score1Text = MakeText(sb.transform, "S1", "0", 34, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42, -24), new Vector2(95, 24));

        _amberSideLabel = MakeText(sb.transform, "AmberLbl", "AMBER", 13, true, ColAmber, TextAnchor.MiddleRight,
            new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-130, 4), new Vector2(-24, 24));
        _amberPips = new Image[EchoMode.HitsToWin];
        for (int i = 0; i < EchoMode.HitsToWin; i++)
        {
            var pip = AddImage(sb, $"AmberPip_{i}", EchoUiArt.Solid, new Color(1, 1, 1, 0.16f));
            SetAnchors(pip.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-44 - i * 26, -16), new Vector2(-24 - i * 26, -10));
            _amberPips[i] = pip;
        }

        // TOP-RIGHT: Ultra-clean Whisper Lab Pills (150ms | SMOOTH | ESC)
        var tr = MakeRect("TopRight", root.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-328, -58), new Vector2(-28, -22));
        (_hudSimBg, _hudSimText) = MakeHudPill(tr.transform, "150ms", 0, 96, ToggleLatency150);
        (_hudMitBg, _hudMitText) = MakeHudPill(tr.transform, "SMOOTH", 104, 206, ToggleMitigation);
        MakeHudPill(tr.transform, "ESC", 214, 300, TogglePauseMenu);

        // CENTER TOAST NOTIFICATION (fadeable gradient ribbon)
        var toast = MakeRect("Toast", root.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-360, -142), new Vector2(360, -96));
        _toastGroup = toast.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.blocksRaycasts = false;
        var tBg = AddImage(toast, "Bg", EchoUiArt.CenterGradient, new Color(0.02f, 0.04f, 0.08f, 0.90f));
        StretchFull(tBg.rectTransform);
        _toastLine = AddImage(toast, "Line", EchoUiArt.CenterGradient, ColCyan);
        SetAnchors(_toastLine.rectTransform, new Vector2(0.15f, 0), new Vector2(0.85f, 0), Vector2.zero, new Vector2(0, 2));
        _toastText = MakeText(toast.transform, "Text", "", 16, true, ColTextMain, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // BOTTOM-LEFT: Frameless Event Feed
        var feed = MakeRect("EventFeed", root.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(32, 26), new Vector2(450, 148));
        var feedBar = AddImage(feed, "LeftAccent", EchoUiArt.Solid, new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.35f));
        SetAnchors(feedBar.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 8), new Vector2(2, -8));
        feedBar.raycastTarget = false;
        _feedText = MakeText(feed.transform, "FeedText", "", 13, false, new Color(0.76f, 0.84f, 0.94f, 0.88f), TextAnchor.LowerLeft,
            Vector2.zero, Vector2.one, new Vector2(12, 4), new Vector2(0, -4));
        _feedText.lineSpacing = 1.25f;

        // BOTTOM-CENTER: Two Crisp Chamfered Ability Icon Slots + Subtle Control Whisper
        _abilityDock = MakeRect("AbilityDock", root.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-104, 54), new Vector2(104, 152));
        (_sonarSweep, _sonarReadyBar, _sonarCdText) = MakeAbilitySlot(_abilityDock.transform, "SonarSlot", EchoUiArt.SonarIcon, "SPACE", -82);
        (_pulseSweep, _pulseReadyBar, _pulseCdText) = MakeAbilitySlot(_abilityDock.transform, "PulseSlot", EchoUiArt.PulseIcon, "LMB · F", 10);

        MakeText(root.transform, "ControlWhisper", "WASD MOVE   ·   MOUSE AIM   ·   SPACE SONAR   ·   LMB FIRE   ·   ESC PAUSE", 12, true,
            new Color(0.74f, 0.82f, 0.94f, 0.56f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-380, 14), new Vector2(380, 36));

        return root;
    }

    private (Image sweep, Image readyBar, Text cdText) MakeAbilitySlot(Transform parent, string name, Sprite icon, string keycap, float xOffset)
    {
        var slot = MakeRect(name, parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(xOffset, 22), new Vector2(xOffset + 72, 94));
        var bg = AddImage(slot, "Bg", EchoUiArt.ChamferPanel, new Color(0.03f, 0.05f, 0.10f, 0.84f));
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var outline = AddImage(slot, "Out", EchoUiArt.ChamferOutline, new Color(1f, 1f, 1f, 0.18f));
        outline.type = Image.Type.Sliced;
        StretchFull(outline.rectTransform);

        var ic = AddImage(slot, "Icon", icon, ColTextMain);
        SetAnchors(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-21, -21), new Vector2(21, 21));

        // Cooldown sweep overlay
        var sweep = AddImage(slot, "Sweep", EchoUiArt.Solid, new Color(0.01f, 0.02f, 0.05f, 0.78f));
        sweep.type = Image.Type.Filled;
        sweep.fillMethod = Image.FillMethod.Vertical;
        sweep.fillOrigin = 0;
        sweep.fillAmount = 0f;
        SetAnchors(sweep.rectTransform, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));

        // Glowing bottom ready accent
        var ready = AddImage(slot, "ReadyBar", EchoUiArt.Solid, ColCyan);
        SetAnchors(ready.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 0), new Vector2(-10, 3));

        var cd = MakeText(slot.transform, "CdText", "", 18, true, ColTextMain, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var keyBg = AddImage(parent.gameObject, name + "_KeyBg", EchoUiArt.Solid, new Color(0.02f, 0.035f, 0.07f, 0.85f));
        SetAnchors(keyBg.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(xOffset + 4, 0), new Vector2(xOffset + 68, 19));
        MakeText(parent, name + "_Key", keycap, 11, true, new Color(0.84f, 0.91f, 1f, 0.95f), TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(xOffset - 6, 0), new Vector2(xOffset + 78, 19));

        return (sweep, ready, cd);
    }

    // -------------------------------------------------------------------------
    //  3. COHESIVE EDITORIAL ESC PAUSE MENU
    // -------------------------------------------------------------------------
    private GameObject BuildPauseMenu(Transform parent)
    {
        var root = MakeRect("PauseMenu", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var scrim = AddImage(root, "Scrim", EchoUiArt.Solid, new Color(0.012f, 0.02f, 0.045f, 0.76f));
        StretchFull(scrim.rectTransform);

        var left = MakeRect("PauseRail", root.transform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(110, 0), new Vector2(560, 0));

        MakeText(left.transform, "Kicker", "SESSION ACTIVE  //  30 HZ", 14, true, ColCyan, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -155), new Vector2(0, -125));
        MakeText(left.transform, "Title", "PAUSED", 64, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(-2, -230), new Vector2(0, -155));
        _pauseMetaText = MakeText(left.transform, "Meta", "LISTEN HOST  ·  0 ms  ·  2 PLAYERS", 15, false, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -268), new Vector2(0, -236));

        // Relay Code banner inside Pause Rail when active
        _pauseRelayBox = MakeRect("PauseRelayBox", left.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -338), new Vector2(-20, -284));
        var prBg = AddImage(_pauseRelayBox, "Bg", EchoUiArt.ChamferPanel, new Color(0.04f, 0.10f, 0.17f, 0.90f));
        prBg.type = Image.Type.Sliced;
        StretchFull(prBg.rectTransform);
        var prOut = AddImage(_pauseRelayBox, "Out", EchoUiArt.ChamferOutline, new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.65f));
        prOut.type = Image.Type.Sliced;
        StretchFull(prOut.rectTransform);
        _pauseRelayText = MakeText(_pauseRelayBox.transform, "Txt", "RELAY CODE:  ------", 16, true, ColCyan, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 0), new Vector2(-108, 0));
        MakeMiniPill(_pauseRelayBox.transform, "COPY CODE", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-104, -16), new Vector2(-10, 16), () =>
        {
            GUIUtility.systemCopyBuffer = ActiveRelayCode;
            Flash($"COPIED RELAY CODE  ·  {ActiveRelayCode}");
        });

        // Clean Left Nav Actions
        _pauseNavButtons = new EchoNavButton[5];
        _pauseNavButtons[0] = MakeEditorialNav(left.transform, "ESC", "RESUME MATCH", -405, () => _pauseOpen = false);
        _pauseNavButtons[1] = MakeEditorialNav(left.transform, "01", "NETCODE & CHEAT LAB", -480, () => { _pauseTab = 0; RefreshPauseTabs(); });
        _pauseNavButtons[2] = MakeEditorialNav(left.transform, "02", "AUDIO SETTINGS", -555, () => { _pauseTab = 1; RefreshPauseTabs(); });
        _pauseNavButtons[3] = MakeEditorialNav(left.transform, "03", "LEAVE MATCH", -630, StopAllConnections, danger: true);
        _pauseLeaveText = _pauseNavButtons[3].Label;
        _pauseNavButtons[4] = MakeEditorialNav(left.transform, "04", "QUIT TO DESKTOP", -705, QuitGame, danger: true);

        // Right Drawer inside Pause Menu
        var drawer = MakeRect("PauseDrawer", root.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(615, -265), new Vector2(1175, 245));
        var dBg = AddImage(drawer, "Bg", EchoUiArt.ChamferPanel, ColDrawerBg);
        dBg.type = Image.Type.Sliced;
        StretchFull(dBg.rectTransform);
        var dOut = AddImage(drawer, "Out", EchoUiArt.ChamferOutline, ColHairline);
        dOut.type = Image.Type.Sliced;
        StretchFull(dOut.rectTransform);
        var dTop = AddImage(drawer, "TopRule", EchoUiArt.Solid, ColCyan);
        SetAnchors(dTop.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -3), new Vector2(148, 0));

        // Tab 0: Netcode & Cheat Lab
        _pauseLabPanel = MakeRect("LabPanel", drawer.transform, Vector2.zero, Vector2.one, new Vector2(36, 32), new Vector2(-36, -32));
        MakeText(_pauseLabPanel.transform, "Heading", "NETCODE & AUTHORITY LAB", 19, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), Vector2.zero);

        (_pauseSimBg, _pauseSimText) = MakeToggleRow(_pauseLabPanel.transform, "150 MS LATENCY SIMULATOR", "Injects artificial packet delay to test RTT & feel.", -46, ToggleLatency150);
        (_pauseMitBg, _pauseMitText) = MakeToggleRow(_pauseLabPanel.transform, "LATENCY MITIGATION", "3-tick interpolation + instant local sonar cue.", -120, ToggleMitigation);
        (_pauseBotBg, _pauseBotText) = MakeToggleRow(_pauseLabPanel.transform, "AI STEALTH BOT (AMBER)", "Spawn or remove an AI opponent (Host/Server only).", -194, ToggleBot);
        _pauseBotRow = _pauseBotBg.transform.parent.parent.gameObject;

        MakeDivider(_pauseLabPanel.transform, "CHEAT VERIFICATION TRIGGERS", -274);

        MakeSecondaryButton(_pauseLabPanel.transform, "[C] 12x FIRE SPAM", new Vector2(0, 1), new Vector2(0.49f, 1), new Vector2(0, -342), new Vector2(0, -298), () => { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("C"); });
        MakeSecondaryButton(_pauseLabPanel.transform, "[X] 50x SPEED HACK", new Vector2(0.51f, 1), new Vector2(1f, 1), new Vector2(0, -342), new Vector2(0, -298), () => { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("X"); });
        MakeSecondaryButton(_pauseLabPanel.transform, "[T] TELEPORT CENTER", new Vector2(0, 1), new Vector2(0.49f, 1), new Vector2(0, -394), new Vector2(0, -350), () => { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("T"); });
        MakeSecondaryButton(_pauseLabPanel.transform, "[G] WRITE SCORE = 9", new Vector2(0.51f, 1), new Vector2(1f, 1), new Vector2(0, -394), new Vector2(0, -350), () => { _pauseOpen = false; EchoPlayer.Local?.TriggerAction("G"); });

        _pauseRefusedText = MakeText(_pauseLabPanel.transform, "Refused", "Server Refused Cheats: 0", 13, true, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -14), new Vector2(0, 12));

        // Tab 1: Audio
        _pauseAudioPanel = MakeRect("AudioPanel", drawer.transform, Vector2.zero, Vector2.one, new Vector2(36, 32), new Vector2(-36, -32));
        MakeText(_pauseAudioPanel.transform, "Heading", "AUDIO MIXER", 19, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), Vector2.zero);
        (_pauseVolSlider, _pauseVolLabel, _pauseMuteLabel) = BuildAudioControls(_pauseAudioPanel.transform, -70);

        return root;
    }

    // -------------------------------------------------------------------------
    //  4. HOST DISCONNECTED / SIGNAL LOST SCREEN
    // -------------------------------------------------------------------------
    private GameObject BuildDisconnectScreen(Transform parent)
    {
        var root = MakeRect("DisconnectScreen", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var scrim = AddImage(root, "Scrim", EchoUiArt.Solid, new Color(0.015f, 0.018f, 0.036f, 0.86f));
        StretchFull(scrim.rectTransform);

        var card = MakeRect("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -145), new Vector2(330, 145));
        var bg = AddImage(card, "Bg", EchoUiArt.ChamferPanel, new Color(0.05f, 0.04f, 0.075f, 0.95f));
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var outline = AddImage(card, "Out", EchoUiArt.ChamferOutline, new Color(ColCrimson.r, ColCrimson.g, ColCrimson.b, 0.65f));
        outline.type = Image.Type.Sliced;
        StretchFull(outline.rectTransform);
        var topLine = AddImage(card, "Top", EchoUiArt.Solid, ColCrimson);
        SetAnchors(topLine.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -4), new Vector2(70, 0));

        MakeText(card.transform, "Kicker", "CONNECTION TERMINATED", 13, true, ColCrimson, TextAnchor.MiddleCenter,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -56), new Vector2(0, -28));
        _discTitle = MakeText(card.transform, "Title", "HOST LEFT THE SESSION", 30, true, ColTextMain, TextAnchor.MiddleCenter,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -108), new Vector2(-24, -60));
        _discBody = MakeText(card.transform, "Body", "", 15, false, ColTextMuted, TextAnchor.MiddleCenter,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(44, -180), new Vector2(-44, -114));

        MakePrimaryButton(card.transform, "RETURN TO TITLE  [ESC]", ColCrimson, ColTextMain,
            new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-150, 32), new Vector2(150, 82), () => HostLeftBanner = false);

        return root;
    }

    // =========================================================================
    //  LIVE FRAME UPDATES
    // =========================================================================

    private void UpdateInGameHud(bool serverOn, bool clientOn, bool isHost)
    {
        long rtt = (clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
        var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;
        bool simOn = sim != null && sim.GetEnabled() && sim.GetLatency() > 0;

        Color rttCol = isHost || rtt < 60 ? ColGreen : rtt < 130 ? ColGold : ColCrimson;
        _rttDot.color = rttCol;
        string rttStr = isHost ? "0 ms" : clientOn ? $"{rtt} ms" : "--";
        string role = isHost ? "LISTEN HOST"
            : serverOn ? "DEDICATED SERVER"
            : EchoPlayer.Local != null ? EchoMode.SideName(EchoPlayer.Local.Side.Value) : "CLIENT";
        string arch = EchoMode.DedicatedOnly ? "DEDICATED" : "LISTEN";
        _telemetryLine1.text = $"{rttStr}   ·   30 HZ   ·   {arch} ({role})";

        if (EchoPlayer.Local != null)
        {
            var lp = EchoPlayer.Local;
            string stealth = lp.IsRevealedNow ? "<color=#FF5B67>EXPOSED</color>" : "<color=#3EF5A2>CLOAKED</color>";
            string cheats = lp.RejectedCheats.Value > 0 ? $"   ·   <color=#FFD24C>{lp.RejectedCheats.Value} REFUSED</color>" : "";
            _telemetryLine2.text = $"{stealth}   ·   {EchoPlayer.All.Count} PLAYERS{cheats}";
        }
        else
        {
            _telemetryLine2.text = $"{EchoPlayer.All.Count} PLAYERS ONLINE";
        }

        bool hasRelay = !string.IsNullOrEmpty(ActiveRelayCode);
        _hudRelayChip.SetActive(hasRelay);
        if (hasRelay) _hudRelayCodeText.text = $"RELAY   {ActiveRelayCode}";

        // Top-Right quick pills state
        _hudSimBg.color = simOn ? new Color(ColCrimson.r, ColCrimson.g, ColCrimson.b, 0.85f) : new Color(0.05f, 0.08f, 0.14f, 0.80f);
        _hudSimText.color = simOn ? Color.white : ColTextMuted;
        _hudMitBg.color = EchoPlayer.MitigationEnabled ? new Color(0.06f, 0.30f, 0.42f, 0.85f) : new Color(0.05f, 0.08f, 0.14f, 0.80f);
        _hudMitText.color = EchoPlayer.MitigationEnabled ? ColCyan : ColTextMuted;

        // Scoreboard
        var gs = EchoGameState.Instance;
        if (gs != null)
        {
            _score0Text.text = gs.Score0.Value.ToString();
            _score1Text.text = gs.Score1.Value.ToString();
            if (_amberSideLabel != null) _amberSideLabel.text = EchoPlayer.HasActiveBot ? "AMBER · BOT" : "AMBER";
            _roundText.text = gs.WinnerSide.Value >= 0 ? "WIN" : $"RD {gs.RoundNumber.Value:00}";
            for (int i = 0; i < _cyanPips.Length; i++)
                _cyanPips[i].color = i < gs.Score0.Value ? ColCyan : new Color(1f, 1f, 1f, 0.14f);
            for (int i = 0; i < _amberPips.Length; i++)
                _amberPips[i].color = i < gs.Score1.Value ? ColAmber : new Color(1f, 1f, 1f, 0.14f);

            // Feed (last 4 lines cleanly)
            int count = gs.Feed.Count;
            int start = Mathf.Max(0, count - 4);
            var sb = new System.Text.StringBuilder();
            for (int i = start; i < count; i++)
            {
                if (i > start) sb.AppendLine();
                sb.Append(gs.Feed[i]);
            }
            _feedText.text = sb.ToString();
        }

        // Toast fade
        float rem = _flashUntil - Time.unscaledTime;
        if (rem > 0f && !string.IsNullOrEmpty(_flashText))
        {
            _toastGroup.alpha = Mathf.Clamp01(rem * 2.2f);
            _toastText.text = _flashText;
            _toastLine.color = _flashAccent;
        }
        else
        {
            _toastGroup.alpha = Mathf.MoveTowards(_toastGroup.alpha, 0f, Time.unscaledDeltaTime * 5f);
        }

        // Ability slots
        bool showAbilities = clientOn && EchoPlayer.Local != null && EchoPlayer.Local.Side.Value < 2;
        _abilityDock.SetActive(showAbilities);
        if (showAbilities)
        {
            var lp = EchoPlayer.Local;
            Color sideCol = EchoMode.ColorForSide(lp.Side.Value);

            float sCd = lp.SonarCooldownRemaining;
            _sonarSweep.fillAmount = Mathf.Clamp01(sCd / EchoPlayer.SonarCooldown);
            _sonarCdText.text = sCd > 0.05f ? sCd.ToString("0.0") : "";
            _sonarReadyBar.color = sCd <= 0.05f ? sideCol : new Color(1f, 1f, 1f, 0.12f);

            float fCd = lp.FireCooldownRemaining;
            _pulseSweep.fillAmount = Mathf.Clamp01(fCd / EchoPlayer.FireCooldown);
            _pulseCdText.text = fCd > 0.05f ? fCd.ToString("0.0") : "";
            _pulseReadyBar.color = fCd <= 0.05f ? sideCol : new Color(1f, 1f, 1f, 0.12f);
        }
    }

    private void UpdatePauseMenu(bool serverOn, bool clientOn, bool isHost)
    {
        long rtt = (clientOn && _manager != null && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
        var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;
        bool simOn = sim != null && sim.GetEnabled() && sim.GetLatency() > 0;

        string role = isHost ? "LISTEN HOST" : serverOn ? "DEDICATED SERVER" : "CLIENT";
        string rttStr = isHost ? "0 ms (Host)" : $"{rtt} ms";
        _pauseMetaText.text = $"{role}   ·   RTT: {rttStr}   ·   {EchoPlayer.All.Count} PLAYERS";

        bool hasRelay = !string.IsNullOrEmpty(ActiveRelayCode);
        _pauseRelayBox.SetActive(hasRelay);
        if (hasRelay) _pauseRelayText.text = $"RELAY CODE:  {ActiveRelayCode}";

        _pauseSimBg.color = simOn ? ColCrimson : ColSurface;
        _pauseSimText.text = simOn ? "ON · 150ms" : "OFF";
        _pauseSimText.color = simOn ? Color.white : ColTextMuted;

        _pauseMitBg.color = EchoPlayer.MitigationEnabled ? ColCyan : ColSurface;
        _pauseMitText.text = EchoPlayer.MitigationEnabled ? "ON" : "OFF";
        _pauseMitText.color = EchoPlayer.MitigationEnabled ? ColObsidian : ColTextMuted;

        if (_pauseBotRow != null)
        {
            _pauseBotRow.SetActive(serverOn);
            bool hasBot = EchoPlayer.HasActiveBot;
            _pauseBotBg.color = hasBot ? ColAmber : ColSurface;
            _pauseBotText.text = hasBot ? "REMOVE" : "SPAWN";
            _pauseBotText.color = hasBot ? ColObsidian : ColTextMain;
        }

        int refused = EchoPlayer.Local != null ? EchoPlayer.Local.RejectedCheats.Value : 0;
        _pauseRefusedText.text = $"Server Refused Cheats: {refused}";
        _pauseLeaveText.text = isHost ? "END HOST SESSION" : "LEAVE MATCH";
        SyncAudioReadouts();
    }

    private void UpdateDisconnectCopy()
    {
        if (EchoMode.DedicatedOnly)
        {
            _discTitle.text = "DEDICATED SERVER OFFLINE";
            _discBody.text = "The dedicated server process stopped or became unreachable. All clients were disconnected from the arena.";
        }
        else
        {
            _discTitle.text = "HOST LEFT THE SESSION";
            _discBody.text = "The Listen Server host closed the game. Because the host also ran the server, the match ended for all connected guests.";
        }
    }

    private void SetMainTab(int tab)
    {
        _mainTab = tab;
        RefreshMainMenuTabs();
    }

    private void RefreshMainMenuTabs()
    {
        if (_mainPlayPanel == null) return;
        _mainPlayPanel.SetActive(_mainTab == 0);
        _mainHowToPanel.SetActive(_mainTab == 1);
        _mainSettingsPanel.SetActive(_mainTab == 2);
        for (int i = 0; i < 3; i++)
            _mainNavButtons[i].SetSelected(i == _mainTab);
        RefreshPlaySubTabs();
        SyncAudioReadouts();
    }

    private void RefreshPlaySubTabs()
    {
        if (EchoMode.DedicatedOnly || _playOnlineView == null) return;
        _playOnlineView.SetActive(_playSubTab == 0);
        _playLanView.SetActive(_playSubTab == 1);
        if (_playBotView != null) _playBotView.SetActive(_playSubTab == 2);
        _tabOnlineLine.color = _playSubTab == 0 ? ColCyan : new Color(1, 1, 1, 0.08f);
        _tabLanLine.color = _playSubTab == 1 ? ColCyan : new Color(1, 1, 1, 0.08f);
        if (_tabBotLine != null) _tabBotLine.color = _playSubTab == 2 ? ColAmber : new Color(1, 1, 1, 0.08f);
        _tabOnlineBtn.GetComponentInChildren<Text>().color = _playSubTab == 0 ? ColTextMain : ColTextMuted;
        _tabLanBtn.GetComponentInChildren<Text>().color = _playSubTab == 1 ? ColTextMain : ColTextMuted;
        if (_tabBotBtn != null) _tabBotBtn.GetComponentInChildren<Text>().color = _playSubTab == 2 ? ColAmber : ColTextMuted;
    }

    private void RefreshPauseTabs()
    {
        if (_pauseLabPanel == null) return;
        _pauseLabPanel.SetActive(_pauseTab == 0);
        _pauseAudioPanel.SetActive(_pauseTab == 1);
        _pauseNavButtons[1].SetSelected(_pauseTab == 0);
        _pauseNavButtons[2].SetSelected(_pauseTab == 1);
    }

    private void SyncAudioReadouts()
    {
        string pct = $"{Mathf.RoundToInt(EchoAudio.MasterVolume * 100)}%";
        string muteTxt = EchoAudio.Muted ? "MUTED" : "ACTIVE";
        if (_mainVolSlider != null) _mainVolSlider.SetValueWithoutNotify(EchoAudio.MasterVolume);
        if (_pauseVolSlider != null) _pauseVolSlider.SetValueWithoutNotify(EchoAudio.MasterVolume);
        if (_mainVolLabel != null) _mainVolLabel.text = $"MASTER VOLUME   ·   {pct}";
        if (_pauseVolLabel != null) _pauseVolLabel.text = $"MASTER VOLUME   ·   {pct}";
        if (_mainMuteLabel != null) _mainMuteLabel.text = muteTxt;
        if (_pauseMuteLabel != null) _pauseMuteLabel.text = muteTxt;
    }

    // =========================================================================
    //  CLEAN UI COMPONENT FACTORIES
    // =========================================================================

    private (Slider slider, Text volLabel, Text muteLabel) BuildAudioControls(Transform parent, float topY)
    {
        var volLbl = MakeText(parent, "VolLbl", "MASTER VOLUME   ·   85%", 13, true, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, topY - 26), new Vector2(0, topY));

        var slGo = MakeRect("VolSlider", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, topY - 64), new Vector2(0, topY - 34));
        var track = AddImage(slGo, "Track", EchoUiArt.Solid, new Color(1f, 1f, 1f, 0.12f), true);
        SetAnchors(track.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -2), new Vector2(0, 2));

        var fillArea = MakeRect("FillArea", slGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var fill = AddImage(fillArea, "Fill", EchoUiArt.Solid, ColCyan);
        SetAnchors(fill.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -2), new Vector2(0, 2));

        var handleArea = MakeRect("HandleArea", slGo.transform, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
        var handle = AddImage(handleArea, "Handle", EchoUiArt.Circle, ColTextMain, true);
        handle.rectTransform.sizeDelta = new Vector2(18, 18);

        var slider = slGo.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = EchoAudio.MasterVolume;
        slider.onValueChanged.AddListener(v => { EchoAudio.SetMasterVolume(v); SyncAudioReadouts(); });

        var muteRow = MakeToggleRow(parent, "SOUND EFFECTS & AMBIENCE", "Toggle procedural sci-fi sonar audio.", topY - 90, () =>
        {
            EchoAudio.SetMuted(!EchoAudio.Muted);
            SyncAudioReadouts();
        });
        muteRow.bg.color = ColSurface;
        return (slider, volLbl, muteRow.txt);
    }

    private (Image bg, Text txt) MakeToggleRow(Transform parent, string title, string subtitle, float topY, Action onClick)
    {
        var row = MakeRect("ToggleRow", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, topY - 68), new Vector2(0, topY));
        var bg = AddImage(row, "RowBg", EchoUiArt.ChamferPanel, new Color(0.06f, 0.09f, 0.15f, 0.65f));
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);

        MakeText(row.transform, "Title", title, 14, true, ColTextMain, TextAnchor.MiddleLeft,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -34), new Vector2(-130, -6));
        MakeText(row.transform, "Sub", subtitle, 12, false, ColTextMuted, TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(1, 1), new Vector2(16, 6), new Vector2(-130, -30));

        var btnGo = MakeRect("Switch", row.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-120, -17), new Vector2(-14, 17));
        var swBg = AddImage(btnGo, "Bg", EchoUiArt.ChamferPanel, ColSurface, true);
        swBg.type = Image.Type.Sliced;
        StretchFull(swBg.rectTransform);
        var btn = btnGo.AddComponent<Button>();
        btn.targetGraphic = swBg;
        btn.onClick.AddListener(() => onClick?.Invoke());
        var txt = MakeText(btnGo.transform, "Txt", "OFF", 12, true, ColTextMain, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        return (swBg, txt);
    }

    private EchoNavButton MakeEditorialNav(Transform parent, string index, string label, float yTop, Action onClick, bool danger = false)
    {
        var go = MakeRect("Nav_" + label, parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, yTop - 60), new Vector2(-30, yTop));
        var nav = go.AddComponent<EchoNavButton>();
        nav.Init(index, label, danger ? ColCrimson : ColCyan, onClick);
        return nav;
    }

    private (Button btn, Image underline) MakeUnderlineTab(Transform parent, string label, float minX, float maxX, Action onClick)
    {
        var go = MakeRect("Tab_" + label, parent, new Vector2(minX, 0), new Vector2(maxX, 1), Vector2.zero, Vector2.zero);
        var bg = AddImage(go, "Hit", EchoUiArt.Solid, new Color(0, 0, 0, 0.001f), true);
        StretchFull(bg.rectTransform);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => onClick?.Invoke());
        MakeText(go.transform, "Label", label, 13, true, ColTextMain, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, new Vector2(0, 6), Vector2.zero);
        var line = AddImage(go, "Line", EchoUiArt.Solid, ColCyan);
        SetAnchors(line.rectTransform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2));
        return (btn, line);
    }

    private Button MakePrimaryButton(Transform parent, string label, Color bgCol, Color textCol, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Action onClick)
    {
        var go = MakeRect("Btn_" + label, parent, aMin, aMax, oMin, oMax);
        var bg = AddImage(go, "Bg", EchoUiArt.ChamferPanel, bgCol, true);
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        cb.pressedColor = new Color(0.82f, 0.88f, 0.92f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());
        MakeText(go.transform, "Label", label, 15, true, textCol, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    private Button MakeSecondaryButton(Transform parent, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Action onClick)
    {
        var go = MakeRect("SecBtn_" + label, parent, aMin, aMax, oMin, oMax);
        var bg = AddImage(go, "Bg", EchoUiArt.ChamferPanel, ColSurface, true);
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var outline = AddImage(go, "Out", EchoUiArt.ChamferOutline, new Color(1f, 1f, 1f, 0.22f));
        outline.type = Image.Type.Sliced;
        StretchFull(outline.rectTransform);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        var cb = btn.colors;
        cb.highlightedColor = new Color(1.35f, 1.45f, 1.65f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());
        MakeText(go.transform, "Label", label, 13, true, ColTextMain, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    private void MakeMiniPill(Transform parent, string label, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Action onClick)
    {
        var go = MakeRect("Pill_" + label, parent, aMin, aMax, oMin, oMax);
        var bg = AddImage(go, "Bg", EchoUiArt.ChamferPanel, new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.22f), true);
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => onClick?.Invoke());
        MakeText(go.transform, "Lbl", label, 11, true, ColCyan, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    private (Image bg, Text txt) MakeHudPill(Transform parent, string label, float x0, float x1, Action onClick)
    {
        var go = MakeRect("HudPill_" + label, parent, new Vector2(0, 0), new Vector2(0, 1), new Vector2(x0, 0), new Vector2(x1, 0));
        var bg = AddImage(go, "Bg", EchoUiArt.ChamferPanel, new Color(0.05f, 0.08f, 0.14f, 0.80f), true);
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var outline = AddImage(go, "Out", EchoUiArt.ChamferOutline, ColHairline);
        outline.type = Image.Type.Sliced;
        StretchFull(outline.rectTransform);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => onClick?.Invoke());
        var txt = MakeText(go.transform, "Lbl", label, 12, true, ColTextMuted, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return (bg, txt);
    }

    private InputField MakeInputField(Transform parent, string name, string initial, string placeholder, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = MakeRect(name, parent, aMin, aMax, oMin, oMax);
        var bg = AddImage(go, "Bg", EchoUiArt.ChamferPanel, ColFieldBg, true);
        bg.type = Image.Type.Sliced;
        StretchFull(bg.rectTransform);
        var outline = AddImage(go, "Out", EchoUiArt.ChamferOutline, new Color(1f, 1f, 1f, 0.22f));
        outline.type = Image.Type.Sliced;
        StretchFull(outline.rectTransform);

        var ph = MakeText(go.transform, "Placeholder", placeholder, 14, false, new Color(0.45f, 0.54f, 0.68f, 0.7f), TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-14, 0));
        var txt = MakeText(go.transform, "Text", initial, 15, true, ColTextMain, TextAnchor.MiddleLeft,
            Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-14, 0));
        txt.supportRichText = false;

        var field = go.AddComponent<InputField>();
        field.targetGraphic = bg;
        field.textComponent = txt;
        field.placeholder = ph;
        field.text = initial;
        field.caretColor = ColCyan;
        field.selectionColor = new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.28f);
        return field;
    }

    private void MakeDivider(Transform parent, string text, float y)
    {
        var row = MakeRect("Divider", parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, y - 20), new Vector2(0, y));
        var l1 = AddImage(row, "L", EchoUiArt.Solid, ColHairline);
        SetAnchors(l1.rectTransform, new Vector2(0, 0.5f), new Vector2(0.28f, 0.5f), new Vector2(0, -1), new Vector2(0, 0));
        var l2 = AddImage(row, "R", EchoUiArt.Solid, ColHairline);
        SetAnchors(l2.rectTransform, new Vector2(0.72f, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -1), new Vector2(0, 0));
        MakeText(row.transform, "Txt", text, 11, true, ColTextMuted, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    public static GameObject MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        SetAnchors(go.GetComponent<RectTransform>(), aMin, aMax, oMin, oMax);
        return go;
    }

    public static void SetAnchors(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
    }

    public static void StretchFull(RectTransform rt) => SetAnchors(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

    public static Image AddImage(GameObject parent, string name, Sprite sprite, Color color, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent.transform, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static Text MakeText(Transform parent, string name, string content, int size, bool bold, Color color, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var go = MakeRect(name, parent, aMin, aMax, oMin, oMax);
        var txt = go.AddComponent<Text>();
        txt.font = bold ? EchoUiArt.FontBold : EchoUiArt.FontRegular;
        txt.fontSize = size;
        txt.text = content;
        txt.color = color;
        txt.alignment = align;
        txt.supportRichText = true;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }
}

// Animated frameless AAA editorial menu button (smooth slide + glowing left accent bar on hover/select)
public class EchoNavButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public Text Label { get; private set; }

    private Image _bg;
    private Image _bar;
    private Text _indexText;
    private RectTransform _textGroup;
    private Color _accent;
    private Action _onClick;
    private bool _hovered;
    private bool _selected;
    private float _anim;

    public void Init(string index, string label, Color accent, Action onClick)
    {
        _accent = accent;
        _onClick = onClick;

        _bg = EchoHud.AddImage(gameObject, "Bg", EchoUiArt.LeftGradient, new Color(1, 1, 1, 0f), true);
        EchoHud.StretchFull(_bg.rectTransform);

        _bar = EchoHud.AddImage(gameObject, "Bar", EchoUiArt.Solid, accent);
        EchoHud.SetAnchors(_bar.rectTransform, new Vector2(0, 0.15f), new Vector2(0, 0.85f), Vector2.zero, new Vector2(3, 0));

        var group = EchoHud.MakeRect("TextGroup", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        _textGroup = group.GetComponent<RectTransform>();

        _indexText = EchoHud.MakeText(group.transform, "Idx", index, 12, true, new Color(0.55f, 0.65f, 0.80f, 0.85f), TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(0, 1), new Vector2(18, 0), new Vector2(56, 0));
        Label = EchoHud.MakeText(group.transform, "Lbl", label, 21, true, new Color(0.86f, 0.91f, 0.98f, 0.92f), TextAnchor.MiddleLeft,
            new Vector2(0, 0), new Vector2(1, 1), new Vector2(60, 0), Vector2.zero);
    }

    public void SetSelected(bool sel) => _selected = sel;
    public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
    public void OnPointerExit(PointerEventData eventData) => _hovered = false;
    public void OnPointerClick(PointerEventData eventData) => _onClick?.Invoke();

    private void Update()
    {
        float target = (_hovered || _selected) ? 1f : 0f;
        _anim = Mathf.MoveTowards(_anim, target, Time.unscaledDeltaTime * 9f);

        _bg.color = new Color(_accent.r, _accent.g, _accent.b, _anim * (_selected ? 0.18f : 0.12f));
        _bar.color = new Color(_accent.r, _accent.g, _accent.b, _anim);
        _indexText.color = Color.Lerp(new Color(0.50f, 0.60f, 0.75f, 0.75f), _accent, _anim);
        Label.color = Color.Lerp(new Color(0.72f, 0.80f, 0.90f, 0.88f), Color.white, _anim);
        _textGroup.anchoredPosition = new Vector2(_anim * 10f, 0f);
    }
}
