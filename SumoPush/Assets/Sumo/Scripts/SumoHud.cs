using System.Collections.Generic;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// <summary>
/// In-game HUD: the big score, the round announcements, the latency readout and the dash
/// meter. The connection controls live in <see cref="SumoMenu"/>.
/// </summary>
public class SumoHud : MonoBehaviour
{
    public static SumoPlayer LocalPlayer;
    public static bool EditingAddress;
    private static readonly List<string> flashes = new List<string>();
    private static float flashUntil;

    private NetworkManager manager;
    private int _lastCountdown = -2;
    private int _lastBlue = -1, _lastOrange = -1;
    private string _lastWinner = string.Empty;
    private bool _winnerInitialized;
    private float _countdownShownAt;
    private float _winnerShownAt;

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
        if (manager == null) manager = InstanceFinder.NetworkManager;
        if (Time.unscaledTime >= flashUntil) flashes.Clear();

        SumoGame game = SumoGame.Instance;
        if (game == null) return;

        int countdown = game.Countdown.Value;
        if (countdown != _lastCountdown)
        {
            if (countdown == 3 || countdown == 2 || countdown == 1) SumoSfx.Beep();
            else if (countdown == 0) SumoSfx.Go();
            _countdownShownAt = Time.unscaledTime;
            _lastCountdown = countdown;
        }

        int blue = game.BlueScore.Value;
        int orange = game.OrangeScore.Value;
        // Only an increase is a score; a reset to 0 is not.
        if (_lastBlue >= 0 && (blue > _lastBlue || orange > _lastOrange)) SumoSfx.Score();
        _lastBlue = blue;
        _lastOrange = orange;

        string winner = game.Winner.Value;
        if (!_winnerInitialized)
        {
            // Joining a match that is already over must not play the win jingle.
            _winnerInitialized = true;
            _lastWinner = winner;
        }
        else if (!string.IsNullOrEmpty(winner) && string.IsNullOrEmpty(_lastWinner))
        {
            SumoSfx.Win();
            _winnerShownAt = Time.unscaledTime;
            _lastWinner = winner;
        }
        else
        {
            _lastWinner = winner;
        }
    }

    private void OnClientState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started) return;
        if (args.ConnectionState != LocalConnectionState.Stopped) return;
        if (SumoMenu.Leaving) return;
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
        SumoUi.Init();

        Matrix4x4 previousMatrix = GUI.matrix;
        float scale = Mathf.Clamp(Screen.height / 720f, 0.7f, 1.7f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        if (!manager.IsClientStarted)
        {
            DrawFlashes(width, height);
            GUI.matrix = previousMatrix;
            return;
        }
        if (SumoMenu.Paused)
        {
            GUI.matrix = previousMatrix;
            return;
        }

        DrawScore(width);
        DrawAnnouncement(width, height);
        DrawStatus(width);
        DrawDash(width, height);
        DrawFlashes(width, height);
        GUI.matrix = previousMatrix;
    }

    private void DrawScore(float width)
    {
        SumoGame game = SumoGame.Instance;
        if (game == null) return;

        GUILayout.BeginArea(new Rect(width * 0.5f - 280f, 10f, 560f, 80f), GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        Color previous = GUI.color;
        GUI.color = SumoArena.SlotColor(0);
        GUILayout.Label($"BLUE {game.BlueScore.Value}", SumoUi.Big);
        GUI.color = Color.white;
        GUILayout.Label(":", SumoUi.Big);
        GUI.color = SumoArena.SlotColor(1);
        GUILayout.Label($"{game.OrangeScore.Value} ORANGE", SumoUi.Big);
        GUI.color = previous;

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        GUILayout.Label($"ROUND {game.Round.Value}   ·   FIRST TO {SumoArena.WinningScore}", SumoUi.Small);
        GUILayout.EndArea();
    }

    private void DrawAnnouncement(float width, float height)
    {
        SumoGame game = SumoGame.Instance;
        string text = null;
        Color colour = Color.white;
        bool pop = false;
        float shownAt = 0f;

        if (game != null)
        {
            int countdown = game.Countdown.Value;
            if (countdown > 0)
            {
                text = countdown.ToString();
                colour = SumoUi.Accent;
                pop = true;
                shownAt = _countdownShownAt;
            }
            else if (countdown == 0)
            {
                text = "GO!";
                colour = new Color(0.45f, 1f, 0.45f);
                pop = true;
                shownAt = _countdownShownAt;
            }
            else if (!string.IsNullOrEmpty(game.Winner.Value))
            {
                text = game.Winner.Value + " WINS";
                colour = game.Winner.Value == "BLUE" ? SumoArena.SlotColor(0) : SumoArena.SlotColor(1);
                pop = true;
                shownAt = _winnerShownAt;
            }
            else if (!game.MatchActive.Value)
            {
                text = "WAITING FOR PLAYERS";
                colour = new Color(0.8f, 0.85f, 1f);
            }
        }

        if (text == null) return;

        float scale = pop ? Mathf.Lerp(1.4f, 1f, SumoUi.Ease((Time.unscaledTime - shownAt) / 0.3f)) : 1f;
        SumoUi.DrawScaledLabel(new Rect(0f, height * 0.32f, width, 90f), text, SumoUi.Centred, colour, scale);
    }

    private void DrawStatus(float width)
    {
        if (!manager.IsClientStarted) return;
        GUILayout.BeginArea(new Rect(width - 250f, 10f, 230f, 70f), GUI.skin.box);
        string role = LocalPlayer != null ? SumoArena.SlotName(LocalPlayer.Slot) : "SPECTATOR";
        GUILayout.Label($"You: {role}", SumoUi.Body);
        GUILayout.Label($"RTT {manager.TimeManager.RoundTripTime} ms", SumoUi.Small);
        GUILayout.Label(SumoMode.Label, SumoUi.Small);
        GUILayout.EndArea();
    }

    private void DrawDash(float width, float height)
    {
        if (LocalPlayer == null) return;
        float ready = LocalPlayer.DashReady01;
        float barWidth = 220f;
        float x = width * 0.5f - barWidth * 0.5f;
        float y = height - 70f;

        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(x, y, barWidth, 14f), Texture2D.whiteTexture);
        GUI.color = ready >= 1f ? SumoUi.Accent : new Color(0.4f, 0.55f, 0.9f);
        GUI.DrawTexture(new Rect(x + 2f, y + 2f, (barWidth - 4f) * ready, 10f), Texture2D.whiteTexture);
        GUI.color = previous;

        GUI.Label(new Rect(x, y - 22f, barWidth, 20f), ready >= 1f ? "SPACE  DASH" : "DASH...", SumoUi.Small);
    }

    private void DrawFlashes(float width, float height)
    {
        if (flashes.Count == 0) return;
        GUILayout.BeginArea(new Rect(width * 0.5f - 300f, height - 150f, 600f, 120f));
        Color previous = GUI.color;
        GUI.color = new Color(1f, 0.75f, 0.35f);
        foreach (string message in flashes)
            GUILayout.Label(">> " + message, SumoUi.Body);
        GUI.color = previous;
        GUILayout.EndArea();
    }
}
