using System.Collections.Generic;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// <summary>
/// IMGUI control room. No prefabs or canvas needed, so the same scene works in both builds.
/// The big score and the centre announcements are for the players; the left panel keeps the
/// connection controls and the demonstration buttons.
/// </summary>
public class SumoHud : MonoBehaviour
{
    public static SumoPlayer LocalPlayer;
    public static bool EditingAddress;
    private static readonly List<string> flashes = new List<string>();
    private static float flashUntil;

    private NetworkManager manager;
    private string address = "127.0.0.1";
    private bool clientWasStarted;
    private Vector2 scroll;

    private GUIStyle title, big, body, small, score, centred;
    private int _lastCountdown = -2;
    private int _lastBlue = -1, _lastOrange = -1;
    private string _lastWinner = string.Empty;

    private void Start()
    {
        manager = InstanceFinder.NetworkManager;
        if (manager == null) return;
        manager.ServerManager.OnServerConnectionState += OnServerState;
        manager.ClientManager.OnClientConnectionState += OnClientState;
    }

    private void OnDestroy()
    {
        if (manager == null) return;
        manager.ServerManager.OnServerConnectionState -= OnServerState;
        manager.ClientManager.OnClientConnectionState -= OnClientState;
    }

    public static void Flash(string message)
    {
        Debug.Log("[Client] Flash: " + message);
        if (Time.unscaledTime >= flashUntil) flashes.Clear();
        flashes.Add(message);
        while (flashes.Count > 4) flashes.RemoveAt(0);
        flashUntil = Time.unscaledTime + 4f;
    }

    private void Update()
    {
        if (Time.unscaledTime >= flashUntil) flashes.Clear();

        SumoGame game = SumoGame.Instance;
        if (game == null) return;

        int countdown = game.Countdown.Value;
        if (countdown != _lastCountdown)
        {
            if (countdown == 3 || countdown == 2 || countdown == 1) SumoSfx.Beep();
            else if (countdown == 0) SumoSfx.Go();
            _lastCountdown = countdown;
        }

        int blue = game.BlueScore.Value;
        int orange = game.OrangeScore.Value;
        if (_lastBlue >= 0 && (blue != _lastBlue || orange != _lastOrange)) SumoSfx.Score();
        _lastBlue = blue;
        _lastOrange = orange;

        string winner = game.Winner.Value;
        if (!string.IsNullOrEmpty(winner) && string.IsNullOrEmpty(_lastWinner)) SumoSfx.Win();
        _lastWinner = winner;
    }

    private void OnClientState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            clientWasStarted = true;
            return;
        }
        if (args.ConnectionState != LocalConnectionState.Stopped || !clientWasStarted) return;
        clientWasStarted = false;
        Flash(SumoMode.Dedicated ? "SERVER CLOSED" : "HOST LEFT");
    }

    private void OnServerState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState != LocalConnectionState.Stopped) return;
        if (manager != null && manager.IsClientStarted) manager.ClientManager.StopConnection();
    }

    private void OnGUI()
    {
        if (manager == null) return;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            score = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            centred = new GUIStyle(GUI.skin.label)
            {
                fontSize = 46,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
        }

        float scale = Mathf.Clamp(Screen.height / 720f, 0.7f, 1.7f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        DrawScore(width);
        DrawAnnouncement(width, height);
        DrawPanel(height);

        EditingAddress = GUI.GetNameOfFocusedControl() == "Address";
    }

    private void DrawScore(float width)
    {
        SumoGame game = SumoGame.Instance;
        if (game == null) return;

        GUILayout.BeginArea(new Rect(width * 0.5f - 280f, 10f, 560f, 80f), GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        GUI.color = SumoArena.SlotColor(0);
        GUILayout.Label($"BLUE {game.BlueScore.Value}", score);
        GUI.color = Color.white;
        GUILayout.Label(":", score);
        GUI.color = SumoArena.SlotColor(1);
        GUILayout.Label($"{game.OrangeScore.Value} ORANGE", score);
        GUI.color = Color.white;
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        GUILayout.Label($"ROUND {game.Round.Value}   ·   FIRST TO {SumoArena.WinningScore}" +
                        $"   ·   {SumoMode.Label}", small);
        GUILayout.EndArea();
    }

    private void DrawAnnouncement(float width, float height)
    {
        SumoGame game = SumoGame.Instance;
        string text = null;
        Color colour = Color.white;

        if (game != null)
        {
            int countdown = game.Countdown.Value;
            if (countdown > 0)
            {
                text = countdown.ToString();
                colour = new Color(1f, 0.86f, 0.35f);
            }
            else if (countdown == 0)
            {
                text = "GO!";
                colour = new Color(0.45f, 1f, 0.45f);
            }
            else if (!string.IsNullOrEmpty(game.Winner.Value))
            {
                text = game.Winner.Value + " WINS";
                colour = game.Winner.Value == "BLUE" ? SumoArena.SlotColor(0) : SumoArena.SlotColor(1);
            }
            else if (manager.IsClientStarted && !game.MatchActive.Value)
            {
                text = "WAITING FOR PLAYERS";
                colour = new Color(0.8f, 0.85f, 1f);
            }
        }

        if (text == null && flashes.Count > 0)
        {
            text = flashes[flashes.Count - 1];
            colour = new Color(1f, 0.75f, 0.35f);
        }
        if (text == null) return;

        GUI.color = colour;
        GUI.Label(new Rect(0f, height * 0.34f, width, 90f), text, centred);
        GUI.color = Color.white;
    }

    private void DrawPanel(float height)
    {
        GUILayout.BeginArea(new Rect(16, 16, 350, height - 32), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);

        SumoGame game = SumoGame.Instance;
        bool serverUp = manager.IsServerStarted;
        bool clientUp = manager.IsClientStarted;

        GUILayout.Label("SUMO PUSH", title);
        GUILayout.Label($"{SumoMode.Label} / FishNet 30 Hz", small);

        string rtt = clientUp ? $"{manager.TimeManager.RoundTripTime} ms" : "--";
        int clients = serverUp ? manager.ServerManager.Clients.Count : 0;
        GUILayout.Label($"Server: {(serverUp ? "ONLINE" : "offline")} ({clients} client(s))", body);
        GUILayout.Label($"Client: {(clientUp ? "ONLINE" : "offline")}   RTT: {rtt}", body);

        if (!clientUp)
        {
            ushort port = manager.TransportManager.Transport.GetPort();
            GUILayout.Label($"{(SumoMode.Dedicated ? "Server" : "Host")} IP (port {port})", small);
            GUI.SetNextControlName("Address");
            address = GUILayout.TextField(address, 64);
            if (GUILayout.Button($"Join {(SumoMode.Dedicated ? "Server" : "Host")}", GUILayout.Height(30)))
            {
                GUI.FocusControl(null);
                manager.TransportManager.Transport.SetClientAddress(address.Trim());
                manager.ClientManager.StartConnection();
            }
        }
        else if (GUILayout.Button("Leave", GUILayout.Height(28)))
        {
            manager.ClientManager.StopConnection();
        }

        if (!serverUp)
        {
            if (!SumoMode.Dedicated || Application.isEditor)
            {
                if (GUILayout.Button(SumoMode.StartLabel, GUILayout.Height(30)))
                {
                    GUI.FocusControl(null);
                    manager.ServerManager.StartConnection();
                    if (!SumoMode.Dedicated)
                    {
                        manager.TransportManager.Transport.SetClientAddress("127.0.0.1");
                        manager.ClientManager.StartConnection();
                    }
                }
            }
            else
            {
                GUILayout.Label("Dedicated build: server starts automatically (or run with -server).", small);
            }
        }
        else if (GUILayout.Button(SumoMode.StopLabel, GUILayout.Height(28)))
        {
            manager.ClientManager.StopConnection();
            manager.ServerManager.StopConnection(true);
        }

        bool simulated = manager.TransportManager.LatencySimulator.GetEnabled();
        if (GUILayout.Button(simulated ? "Latency 150 ms: ON" : "Simulate 150 ms latency", GUILayout.Height(26)))
        {
            manager.TransportManager.LatencySimulator.SetLatency(150);
            manager.TransportManager.LatencySimulator.SetEnabled(!simulated);
            Flash(simulated
                ? "Latency simulation OFF"
                : "Latency ON: 150 ms (enable it on one side only)");
        }

        if (game != null)
        {
            GUILayout.Space(6);
            string role = LocalPlayer != null
                ? SumoArena.SlotName(LocalPlayer.Slot)
                : (clientUp ? "SPECTATOR" : "-");
            GUILayout.Label($"You: {role}    Round {game.Round.Value}", body);
            GUILayout.Label($"Cheats refused: {game.CheatsRefused.Value}" +
                            (game.AiOn.Value ? "    Computer: ON" : ""), small);

            if (game.MatchActive.Value) GUILayout.Label("LIVE - push the other player off", small);
            else if (!string.IsNullOrEmpty(game.Winner.Value)) GUILayout.Label($"{game.Winner.Value} WINS", body);
            else if (serverUp) GUILayout.Label("Waiting for two players", small);
        }

        bool isHost = !SumoMode.Dedicated && serverUp && clientUp
                      && LocalPlayer != null && LocalPlayer.Owner != null && LocalPlayer.Owner.IsLocalClient;
        if (isHost)
        {
            GUILayout.Space(6);
            GUILayout.Label("HOST-ONLY (the guest cannot)", small);
            if (GUILayout.Button("Reset Match")) LocalPlayer.RequestHostReset();
            if (GUILayout.Button("Kick Guest")) LocalPlayer.RequestHostKick();
            if (GUILayout.Button(game != null && game.AiOn.Value ? "Stop Computer" : "Play vs Computer"))
                LocalPlayer.RequestComputer();
        }
        else if (!SumoMode.Dedicated && clientUp && LocalPlayer != null)
        {
            GUILayout.Space(6);
            GUILayout.Label("HOST-ONLY: reset / kick / computer belong to the host", small);
        }

        if (LocalPlayer != null && clientUp)
        {
            GUILayout.Space(6);
            GUILayout.Label("CHEAT ATTEMPTS (the server refuses these)", small);
            if (GUILayout.Button("1  +1 score (cheat)")) LocalPlayer.RequestCheatScore();
            if (GUILayout.Button("2  long push (cheat)")) LocalPlayer.RequestCheatPush();
            if (GUILayout.Button("3  speed x10 (cheat)")) LocalPlayer.RequestCheatSpeed();
        }

        GUILayout.Space(6);
        GUILayout.Label("WASD / arrows move, SPACE dashes.", small);

        if (game != null && game.Feed.Count > 0)
        {
            GUILayout.Space(6);
            GUILayout.Label("SERVER LOG", small);
            foreach (string line in game.Feed) GUILayout.Label(line, small);
        }

        foreach (string message in flashes) GUILayout.Label(">> " + message, body);

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
