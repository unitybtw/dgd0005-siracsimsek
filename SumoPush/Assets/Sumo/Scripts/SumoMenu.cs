using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Front-end and pause menu. It drives the same FishNet calls the old HUD used, so the
/// network behaviour of the game is unchanged; only the presentation is different.
/// </summary>
public class SumoMenu : MonoBehaviour
{
    private enum Front
    {
        Title,
        Join,
        Settings,
    }

    private NetworkManager _manager;
    private Front _front = Front.Title;
    private bool _paused;
    private bool _practice;
    private bool _wasClientUp;
    private float _joinAt;
    private string _message = string.Empty;
    private string _address = "127.0.0.1";
    private float _volume = 0.8f;
    private bool _shake = true;
    private Vector2 _pauseScroll;
    private float _frontShownAt;
    private float _pausedAt;

    private bool ClientUp => _manager != null && _manager.IsClientStarted;
    private bool ServerUp => _manager != null && _manager.IsServerStarted;
    public static bool Paused { get; private set; }

    /// <summary>True while a deliberate Leave is in progress, so it is not reported as a disconnect.</summary>
    public static bool Leaving { get; private set; }

    private void Start()
    {
        _manager = InstanceFinder.NetworkManager;
        _volume = Mathf.Clamp01(PlayerPrefs.GetFloat("sumo.volume", 0.8f));
        _shake = PlayerPrefs.GetInt("sumo.shake", 1) == 1;
        ApplySettings();
    }

    private void OnDisable()
    {
        Paused = false;
    }

    private void Update()
    {
        if (_manager == null)
        {
            Paused = false;
            return;
        }

        var keyboard = Keyboard.current;
        if (ClientUp && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            _paused = !_paused;
            if (_paused) _pausedAt = Time.unscaledTime;
        }
        if (!ClientUp) _paused = false;
        Paused = _paused;

        if (_wasClientUp && !ClientUp) _message = "DISCONNECTED";
        _wasClientUp = ClientUp;
        if (Leaving && !ClientUp) Leaving = false;

        if (_joinAt > 0f)
        {
            if (ClientUp) _joinAt = 0f;
            else if (Time.time - _joinAt > 8f)
            {
                _message = "CONNECTION FAILED - is the server running?";
                _joinAt = 0f;
            }
        }

        // Practice mode: enable the computer once the host server is up and initialized.
        if (_practice && ServerUp && SumoGame.Instance != null && SumoGame.Instance.IsServerInitialized)
        {
            SumoGame.Instance.ServerSetAi(true);
            _practice = false;
        }
    }

    private void OnGUI()
    {
        if (_manager == null) return;
        SumoUi.Init();

        Matrix4x4 previousMatrix = GUI.matrix;
        float scale = Mathf.Clamp(Screen.height / 720f, 0.7f, 1.7f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        if (!ClientUp)
        {
            SumoUi.DimBackground(width, height);
            DrawFront(width, height);
        }
        else if (_paused)
        {
            SumoUi.DimBackground(width, height);
            DrawPause(width, height);
        }

        // Only the Join screen owns the address field; otherwise a stored focus name would
        // keep disabling player input after leaving that screen.
        SumoHud.EditingAddress = !ClientUp && _front == Front.Join
            && GUI.GetNameOfFocusedControl() == "Address";
        GUI.matrix = previousMatrix;
    }

    // ---------------------------------------------------------------- front-end

    private void DrawFront(float width, float height)
    {
        float panelWidth = Mathf.Min(430f, width - 80f);
        SumoUi.Panel(40f, 40f, panelWidth, height - 80f);

        float appear = SumoUi.Ease((Time.unscaledTime - _frontShownAt) / 0.3f);
        float slide = (1f - appear) * 26f;
        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, appear);
        GUILayout.BeginArea(new Rect(64f - slide, 64f, panelWidth - 48f, height - 128f));

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
        SumoUi.Label("SUMO", SumoUi.Title, Color.white);
        SumoUi.Label("PUSH", SumoUi.Title, Color.Lerp(SumoUi.Accent, Color.white, pulse * 0.35f));
        SumoUi.Label("DGD0005 · FINAL PROJECT · FISHNET 30 Hz", SumoUi.Small, SumoUi.Dim);
        GUILayout.Space(18f);

        switch (_front)
        {
            case Front.Title:
                DrawTitleButtons();
                break;
            case Front.Join:
                DrawJoin();
                break;
            case Front.Settings:
                DrawSettings(true);
                break;
        }

        if (!string.IsNullOrEmpty(_message))
        {
            GUILayout.Space(10f);
            SumoUi.Label(_message, SumoUi.Body, SumoUi.Orange);
        }

        GUILayout.FlexibleSpace();
        ushort port = _manager.TransportManager.Transport.GetPort();
        string serverState = ServerUp ? $"SERVER ONLINE :{port}" : $"PORT {port}";
        SumoUi.Label($"{SumoMode.Label}   ·   {serverState}", SumoUi.Small, SumoUi.Dim);

        GUILayout.EndArea();
        GUI.color = previous;
    }

    private void DrawTitleButtons()
    {
        if (!SumoMode.Dedicated)
        {
            if (SumoUi.Button("PLAY OFFLINE VS BOT", SumoUi.Accent)) { _message = string.Empty; StartHost(true); return; }
            if (SumoUi.Button("HOST MATCH", SumoUi.Blue)) { _message = string.Empty; StartHost(false); return; }
        }
        else
        {
            if (!ServerUp && (!SumoMode.Dedicated || Application.isEditor))
            {
                if (SumoUi.Button("START SERVER", SumoUi.Blue)) { _message = string.Empty; StartServer(); return; }
            }
            else if (ServerUp)
            {
                SumoUi.Label("The server is running. Join it to watch or play.", SumoUi.Small, SumoUi.Dim);
            }
        }

        if (SumoUi.Button(SumoMode.Dedicated ? "JOIN SERVER" : "JOIN MATCH", new Color(0.3f, 0.42f, 0.6f))) { _message = string.Empty; SetFront(Front.Join); return; }
        if (SumoUi.Button("SETTINGS", new Color(0.3f, 0.42f, 0.6f))) { SetFront(Front.Settings); return; }
        if (SumoUi.Button("QUIT", new Color(0.35f, 0.25f, 0.25f))) Quit();

        GUILayout.Space(14f);
        SumoUi.Label("Offline practice: no internet or second player needed.", SumoUi.Small, SumoUi.Dim);
        SumoUi.Label("WASD / arrows move, SPACE dashes, ESC opens the menu.", SumoUi.Small, SumoUi.Dim);
        SumoUi.Label("First to 5 falls wins.", SumoUi.Small, SumoUi.Dim);
    }

    private void DrawJoin()
    {
        SumoUi.Label(SumoMode.Dedicated ? "JOIN SERVER" : "JOIN MATCH", SumoUi.Heading, Color.white);
        GUILayout.Space(8f);
        SumoUi.Label($"{(SumoMode.Dedicated ? "Server" : "Host")} IP address  (port {_manager.TransportManager.Transport.GetPort()})", SumoUi.Small, SumoUi.Dim);
        GUI.SetNextControlName("Address");
        _address = GUILayout.TextField(_address, 64, SumoUi.Field, GUILayout.Height(30f));
        GUILayout.Space(8f);
        if (SumoUi.Button("CONNECT", SumoUi.Blue)) { GUI.FocusControl(null); Join(); return; }
        if (SumoUi.Button("BACK", new Color(0.3f, 0.42f, 0.6f)))
        {
            _joinAt = 0f;
            SetFront(Front.Title);
        }
    }

    private void DrawSettings(bool showBack)
    {
        SumoUi.Label("SETTINGS", SumoUi.Heading, Color.white);
        GUILayout.Space(8f);
        SumoUi.Label($"Master volume  {(int)(_volume * 100)}%", SumoUi.Body, Color.white);
        float volume = GUILayout.HorizontalSlider(_volume, 0f, 1f);
        if (!Mathf.Approximately(volume, _volume)) { _volume = volume; ApplySettings(); }
        bool shake = GUILayout.Toggle(_shake, " Camera shake", GUI.skin.toggle);
        if (shake != _shake) { _shake = shake; ApplySettings(); }
        GUILayout.Space(8f);
        if (showBack && SumoUi.Button("BACK", new Color(0.3f, 0.42f, 0.6f))) SetFront(Front.Title);
    }

    // ---------------------------------------------------------------- pause

    private void DrawPause(float width, float height)
    {
        float panelWidth = Mathf.Min(430f, width - 80f);
        SumoUi.Panel(width * 0.5f - panelWidth * 0.5f, 40f, panelWidth, height - 80f);
        float appear = SumoUi.Ease((Time.unscaledTime - _pausedAt) / 0.25f);
        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, appear);
        GUILayout.BeginArea(new Rect(width * 0.5f - panelWidth * 0.5f + 24f, 64f, panelWidth - 48f, height - 128f));
        _pauseScroll = GUILayout.BeginScrollView(_pauseScroll);

        SumoUi.Label("PAUSED", SumoUi.Heading, Color.white);

        SumoGame game = SumoGame.Instance;
        bool host = !SumoMode.Dedicated && ServerUp && ClientUp
                    && SumoHud.LocalPlayer != null && SumoHud.LocalPlayer.Owner != null
                    && SumoHud.LocalPlayer.Owner.IsLocalClient;

        if (SumoUi.Button("RESUME", SumoUi.Blue)) { _paused = false; GUILayout.EndScrollView(); GUILayout.EndArea(); GUI.color = previous; return; }
        if (host && game != null && SumoHud.LocalPlayer != null)
        {
            if (SumoUi.Button("REMATCH", new Color(0.3f, 0.5f, 0.35f))) SumoHud.LocalPlayer.RequestHostReset();
            if (SumoUi.Button(game.AiOn.Value ? "STOP COMPUTER" : "PLAY VS COMPUTER", new Color(0.3f, 0.5f, 0.35f))) SumoHud.LocalPlayer.RequestComputer();
        }
        if (SumoUi.Button("LEAVE MATCH", new Color(0.5f, 0.3f, 0.25f))) { Leave(); GUILayout.EndScrollView(); GUILayout.EndArea(); GUI.color = previous; return; }

        GUILayout.Space(10f);
        DrawSettings(false);

        GUILayout.Space(14f);
        SumoUi.Label("DEMO / VERIFICATION", SumoUi.Heading, SumoUi.Accent);
        SumoUi.Label("These buttons exist to show authority, cheating and latency in the videos.", SumoUi.Small, SumoUi.Dim);

        if (_manager.IsClientStarted)
        {
            string rtt = $"{_manager.TimeManager.RoundTripTime} ms";
            SumoUi.Label($"RTT {rtt}   ·   You: {(SumoHud.LocalPlayer != null ? SumoArena.SlotName(SumoHud.LocalPlayer.Slot) : "SPECTATOR")}",
                SumoUi.Body, Color.white);
        }

        bool simulated = _manager.TransportManager.LatencySimulator.GetEnabled();
        if (SumoUi.Button(simulated ? "LATENCY 150 ms: ON" : "SIMULATE 150 ms LATENCY", new Color(0.45f, 0.4f, 0.25f), 30f))
        {
            _manager.TransportManager.LatencySimulator.SetLatency(150);
            _manager.TransportManager.LatencySimulator.SetEnabled(!simulated);
        }

        if (host && SumoHud.LocalPlayer != null)
        {
            if (SumoUi.Button("HOST: KICK GUEST", new Color(0.45f, 0.3f, 0.3f), 28f)) SumoHud.LocalPlayer.RequestHostKick();
        }

        if (SumoHud.LocalPlayer != null && _manager.IsClientStarted)
        {
            if (SumoUi.Button("CHEAT 1: +1 SCORE", new Color(0.45f, 0.3f, 0.3f), 28f)) SumoHud.LocalPlayer.RequestCheatScore();
            if (SumoUi.Button("CHEAT 2: LONG PUSH", new Color(0.45f, 0.3f, 0.3f), 28f)) SumoHud.LocalPlayer.RequestCheatPush();
            if (SumoUi.Button("CHEAT 3: SPEED x10", new Color(0.45f, 0.3f, 0.3f), 28f)) SumoHud.LocalPlayer.RequestCheatSpeed();
        }

        if (game != null && game.Feed.Count > 0)
        {
            GUILayout.Space(8f);
            SumoUi.Label("SERVER LOG", SumoUi.Small, SumoUi.Dim);
            foreach (string line in game.Feed) SumoUi.Label(line, SumoUi.Small, SumoUi.Dim);
        }

        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.color = previous;
    }

    // ---------------------------------------------------------------- actions

    private void StartHost(bool computer)
    {
        _practice = computer;
        _manager.TransportManager.Transport.SetClientAddress("127.0.0.1");
        if (!_manager.IsServerStarted) _manager.ServerManager.StartConnection();
        if (!_manager.IsClientStarted) _manager.ClientManager.StartConnection();
    }

    private void StartServer()
    {
        if (!_manager.IsServerStarted) _manager.ServerManager.StartConnection();
    }

    private void Join()
    {
        _joinAt = Time.time;
        _manager.TransportManager.Transport.SetClientAddress(_address.Trim());
        if (!_manager.IsClientStarted) _manager.ClientManager.StartConnection();
    }

    private void Leave()
    {
        _paused = false;
        Leaving = true;
        _wasClientUp = false;
        _message = string.Empty;
        _manager.ClientManager.StopConnection();
        if (_manager.IsServerStarted) _manager.ServerManager.StopConnection(true);
        SetFront(Front.Title);
    }

    private void SetFront(Front front)
    {
        _front = front;
        _frontShownAt = Time.unscaledTime;
        GUI.FocusControl(null);
    }

    private void ApplySettings()
    {
        _volume = Mathf.Clamp01(_volume);
        AudioListener.volume = _volume;
        SumoCamera.ShakeEnabled = _shake;
        PlayerPrefs.SetFloat("sumo.volume", _volume);
        PlayerPrefs.SetInt("sumo.shake", _shake ? 1 : 0);
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
