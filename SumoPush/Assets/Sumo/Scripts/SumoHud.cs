using System.Collections.Generic;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// <summary>
/// IMGUI control room. No prefabs or canvas needed, so the same scene works in both builds.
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
    private GUIStyle title;
    private GUIStyle body;
    private GUIStyle small;
    private Vector2 scroll;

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
            title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        }

        float scale = Mathf.Clamp(Screen.width / 1280f, 0.7f, 1.5f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUILayout.BeginArea(new Rect(16, 16, 360, Screen.height / scale - 32), GUI.skin.box);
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

        EditingAddress = GUI.GetNameOfFocusedControl() == "Address";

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
            GUILayout.Label($"BLUE {game.BlueScore.Value} : {game.OrangeScore.Value} ORANGE", title);
            GUILayout.Label($"Round {game.Round.Value}   Cheats refused: {game.CheatsRefused.Value}", body);

            string role = LocalPlayer != null
                ? SumoArena.SlotName(LocalPlayer.Slot)
                : (clientUp ? "SPECTATOR" : "-");
            GUILayout.Label($"You: {role}", body);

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
        }
        else if (!SumoMode.Dedicated && clientUp && LocalPlayer != null)
        {
            GUILayout.Space(6);
            GUILayout.Label("HOST-ONLY: reset / kick belong to the host", small);
        }

        if (LocalPlayer != null && clientUp)
        {
            GUILayout.Space(6);
            GUILayout.Label("CHEAT ATTEMPTS (the server refuses these)", small);
            if (GUILayout.Button("1  +1 score (cheat)")) LocalPlayer.RequestCheatScore();
            if (GUILayout.Button("2  long push (cheat)")) LocalPlayer.RequestCheatPush();
            if (GUILayout.Button("3  speed x10 (cheat)")) LocalPlayer.RequestCheatSpeed();
            GUILayout.Label("WASD / arrows move, SPACE dashes, keys 1-3 cheat", small);
        }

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
