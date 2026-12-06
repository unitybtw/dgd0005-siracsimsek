using FishNet.Connection;
using FishNet.Managing.Logging;
using FishNet.Managing.Server;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

/// <summary>
/// Match state for Sumo Push. Scores, positions, falls and the winner are decided here,
/// on the server, never on a client.
/// </summary>
public class SumoGame : NetworkBehaviour
{
    public static SumoGame Instance { get; private set; }

    public SumoPlayer Blue;
    public SumoPlayer Orange;

    public readonly SyncVar<int> BlueScore = new SyncVar<int>();
    public readonly SyncVar<int> OrangeScore = new SyncVar<int>();
    public readonly SyncVar<int> Round = new SyncVar<int>(1);
    public readonly SyncVar<bool> MatchActive = new SyncVar<bool>();
    public readonly SyncVar<string> Winner = new SyncVar<string>(string.Empty);
    public readonly SyncVar<int> CheatsRefused = new SyncVar<int>();
    public readonly SyncList<string> Feed = new SyncList<string>();

    private bool _roundPaused;
    private double _resumeAt;
    private bool _autoReset;
    private double _resetAt;
    private readonly int[] _slotClient = { -1, -1 };

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        TimeManager.OnTick += OnTick;
    }

    public override void OnStopNetwork()
    {
        TimeManager.OnTick -= OnTick;
        base.OnStopNetwork();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        NetworkManager.SceneManager.OnClientLoadedStartScenes += OnClientLoaded;
        NetworkManager.ServerManager.OnRemoteConnectionState += OnRemoteState;
        ServerResetMatch();
        ServerLog("Server ready (30 Hz). First to 5 wins.");
    }

    public override void OnStopServer()
    {
        NetworkManager.SceneManager.OnClientLoadedStartScenes -= OnClientLoaded;
        NetworkManager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
        base.OnStopServer();
    }

    public void RegisterPlayer(SumoPlayer player)
    {
        if (player.Slot == 0) Blue = player;
        else Orange = player;
    }

    // ---------------------------------------------------------------- ownership

    private void OnClientLoaded(NetworkConnection connection, bool asServer)
    {
        if (!asServer) return;
        // The host can receive the loaded-scenes callback more than once for its own
        // connection. Never let one connection take both bodies.
        if (OwnsAny(connection)) return;
        if (FreePlayer() != null)
        {
            AssignFree(connection);
        }
        else
        {
            ServerLog($"client {connection.ClientId} joined as SPECTATOR (match full)");
            TargetSpectator(connection);
        }
    }

    private bool OwnsAny(NetworkConnection connection)
    {
        return _slotClient[0] == connection.ClientId || _slotClient[1] == connection.ClientId;
    }

    private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != RemoteConnectionState.Stopped) return;
        for (int slot = 0; slot < 2; slot++)
        {
            if (_slotClient[slot] != connection.ClientId) continue;
            _slotClient[slot] = -1;
            SumoPlayer player = slot == 0 ? Blue : Orange;
            if (player != null)
            {
                if (player.OwnerId == connection.ClientId) player.NetworkObject.RemoveOwnership();
                ServerLog($"client {connection.ClientId} left {SumoArena.SlotName(slot)}");
            }
        }
        RefreshMatch();
    }

    private SumoPlayer FreePlayer()
    {
        if (Blue != null && !IsOwned(Blue)) return Blue;
        if (Orange != null && !IsOwned(Orange)) return Orange;
        return null;
    }

    private void AssignFree(NetworkConnection connection)
    {
        SumoPlayer player = FreePlayer();
        if (player == null) return;
        player.NetworkObject.GiveOwnership(connection);
        _slotClient[player.Slot] = connection.ClientId;
        ServerLog($"client {connection.ClientId} claimed {SumoArena.SlotName(player.Slot)}");
        RefreshMatch();
    }

    private static bool IsOwned(SumoPlayer player)
    {
        return player != null && player.Owner != null && player.Owner.IsActive;
    }

    private void RefreshMatch()
    {
        bool both = IsOwned(Blue) && IsOwned(Orange);
        if (both && !MatchActive.Value && string.IsNullOrEmpty(Winner.Value))
        {
            ResetPositions();
            ServerLog("Both players connected. Fight!");
        }
        MatchActive.Value = both;
    }

    // ---------------------------------------------------------------- server tick

    private void OnTick()
    {
        if (!IsServerInitialized) return;
        EnsureHostOwnership();

        double now = TimeManager.TicksToTime();
        if (_roundPaused)
        {
            if (now >= _resumeAt)
            {
                _roundPaused = false;
                ResetPositions();
            }
            return;
        }
        if (!string.IsNullOrEmpty(Winner.Value))
        {
            if (_autoReset && now >= _resetAt) ServerResetMatch();
            return;
        }
        if (!MatchActive.Value || !IsOwned(Blue) || !IsOwned(Orange)) return;

        float dt = (float)TimeManager.TickDelta;
        if (Blue.IsFalling) Blue.ServerFallStep(dt); else Blue.ServerStep(dt);
        if (Orange.IsFalling) Orange.ServerFallStep(dt); else Orange.ServerStep(dt);

        ResolveCollision();
        CheckFall(Blue, now);
        CheckFall(Orange, now);
    }

    /// <summary>
    /// The listen host is also a client, but FishNet's scene-load callback is client-side on
    /// that instance, so make sure the host connection still gets a body.
    /// </summary>
    private void EnsureHostOwnership()
    {
        if (!NetworkManager.IsClientStarted) return;
        NetworkConnection host = NetworkManager.ClientManager.Connection;
        if (host == null || !host.IsActive) return;
        if (OwnsAny(host)) return;
        AssignFree(host);
    }

    private void ResolveCollision()
    {
        if (Blue.IsFalling || Orange.IsFalling) return;
        Vector2 delta = Orange.Flat - Blue.Flat;
        float distance = delta.magnitude;
        float contact = SumoArena.PlayerRadius * 2.4f;
        if (distance < 0.0001f || distance >= contact) return;

        Vector2 normal = delta / distance;
        float overlap = contact - distance;
        Blue.ServerNudge(-normal * (overlap * 0.5f));
        Orange.ServerNudge(normal * (overlap * 0.5f));

        float closing = Vector2.Dot(Blue.Velocity - Orange.Velocity, normal);
        if (closing <= 0f) return;
        Blue.ServerAddVelocity(-normal * closing * 0.55f);
        Orange.ServerAddVelocity(normal * closing * 0.55f);
    }

    private void CheckFall(SumoPlayer player, double now)
    {
        if (!player.IsFalling || player.FallReported) return;
        if (player.transform.position.y > SumoArena.FallY) return;
        player.MarkFallReported();
        ScoreFall(player, now);
    }

    private void ScoreFall(SumoPlayer loser, double now)
    {
        if (_roundPaused || !string.IsNullOrEmpty(Winner.Value)) return;
        SumoPlayer winner = Opponent(loser);
        if (winner == null) return;

        if (winner.Slot == 0) BlueScore.Value++;
        else OrangeScore.Value++;
        Round.Value++;

        ServerLog($"{SumoArena.SlotName(loser.Slot)} fell. {SumoArena.SlotName(winner.Slot)} scores " +
                  $"{BlueScore.Value}:{OrangeScore.Value}.");

        if (BlueScore.Value >= SumoArena.WinningScore || OrangeScore.Value >= SumoArena.WinningScore)
        {
            Winner.Value = SumoArena.SlotName(winner.Slot);
            MatchActive.Value = false;
            _autoReset = true;
            _resetAt = now + 8;
            ServerLog($"{Winner.Value} WINS {BlueScore.Value}:{OrangeScore.Value}. Reset in 8 s.");
        }
        else
        {
            _roundPaused = true;
            _resumeAt = now + 1.6;
        }
    }

    private void ResetPositions()
    {
        if (Blue != null && Blue.IsServerInitialized) Blue.ServerPlace(SumoArena.BlueSpawn);
        if (Orange != null && Orange.IsServerInitialized) Orange.ServerPlace(SumoArena.OrangeSpawn);
    }

    // ---------------------------------------------------------------- public server operations

    public void ServerResetMatch()
    {
        if (!IsServerInitialized) return;
        BlueScore.Value = 0;
        OrangeScore.Value = 0;
        Round.Value = 1;
        Winner.Value = string.Empty;
        CheatsRefused.Value = 0;
        _roundPaused = false;
        _autoReset = false;
        ResetPositions();
        MatchActive.Value = IsOwned(Blue) && IsOwned(Orange);
        ServerLog("Match reset. First to 5 wins.");
    }

    public void ServerKick(int slot)
    {
        SumoPlayer player = slot == 0 ? Blue : Orange;
        if (!IsOwned(player)) return;
        NetworkConnection connection = player.Owner;
        ServerLog($"Host kicked {SumoArena.SlotName(slot)} (client {connection.ClientId}).");
        connection.Kick(KickReason.UnusualActivity, LoggingType.Common, "Kicked by the host.");
    }

    public void ServerCheatRefused(NetworkConnection connection, string what)
    {
        CheatsRefused.Value++;
        ServerLog($"CHEAT REFUSED from client {(connection != null ? connection.ClientId : -1)}: {what}");
        if (connection != null && connection.IsActive)
            TargetToast(connection, "REJECTED: " + what);
    }

    /// <summary>
    /// Called when a guest sends a host-only request. The server keeps the action, so the
    /// guest sees a visible refusal instead of a silent failure.
    /// </summary>
    public void ServerHostOnlyRefused(NetworkConnection connection, string what)
    {
        ServerLog($"HOST-ONLY REFUSED from client {(connection != null ? connection.ClientId : -1)}: {what}");
        if (connection != null && connection.IsActive)
            TargetToast(connection, "HOST ONLY: " + what);
    }

    public SumoPlayer Opponent(SumoPlayer player)
    {
        if (player == null) return null;
        return player.Slot == 0 ? Orange : Blue;
    }

    public void ServerLog(string line)
    {
        if (!IsServerInitialized) return;
        Feed.Add(line);
        while (Feed.Count > 6) Feed.RemoveAt(0);
        Debug.Log("[Server] " + line);
    }

    [TargetRpc]
    private void TargetToast(NetworkConnection target, string message) => SumoHud.Flash(message);

    [TargetRpc]
    private void TargetSpectator(NetworkConnection target) =>
        SumoHud.Flash("SPECTATOR: match full, watching the live state");
}
