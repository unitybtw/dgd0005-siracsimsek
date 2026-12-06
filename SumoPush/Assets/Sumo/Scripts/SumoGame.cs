using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing.Logging;
using FishNet.Managing.Server;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

/// <summary>
/// Match state for Sumo Push. Scores, positions, falls and the winner are decided here,
/// on the server, never on a client. The round phase (countdown, fight, goal, match over)
/// is a SyncVar so both screens show the same loop.
/// </summary>
public class SumoGame : NetworkBehaviour
{
    public enum RoundPhase
    {
        Waiting = 0,
        Countdown = 1,
        Fight = 2,
        Goal = 3,
        MatchOver = 4,
    }

    public static SumoGame Instance { get; private set; }

    public SumoPlayer Blue;
    public SumoPlayer Orange;

    public readonly SyncVar<int> BlueScore = new SyncVar<int>();
    public readonly SyncVar<int> OrangeScore = new SyncVar<int>();
    public readonly SyncVar<int> Round = new SyncVar<int>(1);
    public readonly SyncVar<bool> MatchActive = new SyncVar<bool>();
    public readonly SyncVar<string> Winner = new SyncVar<string>(string.Empty);
    public readonly SyncVar<int> CheatsRefused = new SyncVar<int>();
    public readonly SyncVar<int> Phase = new SyncVar<int>();
    public readonly SyncVar<int> Countdown = new SyncVar<int>(-1);
    public readonly SyncVar<bool> AiOn = new SyncVar<bool>();
    public readonly SyncList<string> Feed = new SyncList<string>();

    private bool _aiEnabled;
    private double _phaseEndsAt;
    private double _aiDashAt;
    private double _aiReactAt;
    private Vector2 _aiSteer;
    private double _pausedAt;
    private double _nextImpactAt;
    private bool _autoReset;
    private double _resetAt;
    private readonly Queue<NetworkConnection> _waiting = new Queue<NetworkConnection>();

    public bool AiEnabled => _aiEnabled;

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
        // Scene objects survive a server restart, so clear everything from the last session:
        // a stale AI flag or spectator queue would take over the new match.
        _aiEnabled = false;
        AiOn.Value = false;
        _waiting.Clear();
        _autoReset = false;
        ServerResetMatch();
        ServerLog("Server ready (30 Hz). First to 5 wins.");
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ai") >= 0)
            ServerSetAi(true);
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
            _waiting.Enqueue(connection);
            TargetSpectator(connection);
        }
    }

    private bool OwnsAny(NetworkConnection connection)
    {
        if (connection == null) return false;
        return (Blue != null && Blue.Owner == connection)
            || (Orange != null && Orange.Owner == connection);
    }

    private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != RemoteConnectionState.Stopped) return;
        for (int slot = 0; slot < 2; slot++)
        {
            SumoPlayer player = slot == 0 ? Blue : Orange;
            if (player == null || player.OwnerId != connection.ClientId) continue;
            // The fall was already in progress, so the opponent still earns the point.
            if (player.IsFalling && !player.FallReported && (RoundPhase)Phase.Value == RoundPhase.Fight)
                ScoreFall(player, TimeManager.TicksToTime());
            player.NetworkObject.RemoveOwnership();
            ServerLog($"client {connection.ClientId} left {SumoArena.SlotName(slot)}");
        }
        RefreshMatch();
        PromoteWaiting();
    }

    /// <summary>Gives a freed body to the first spectator who is still connected.</summary>
    private void PromoteWaiting()
    {
        while (_waiting.Count > 0)
        {
            NetworkConnection next = _waiting.Dequeue();
            if (next == null || !next.IsActive) continue;
            if (FreePlayer() == null) return;
            AssignFree(next);
            return;
        }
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
        // A body that is mid-fall would instantly lose the round for its new owner.
        if (player.IsFalling)
            player.ServerPlace(player.Slot == 0 ? SumoArena.BlueSpawn : SumoArena.OrangeSpawn);
        player.NetworkObject.GiveOwnership(connection);
        ServerLog($"client {connection.ClientId} claimed {SumoArena.SlotName(player.Slot)}");
        RefreshMatch();
    }

    private static bool IsOwned(SumoPlayer player)
    {
        return player != null && player.Owner != null && player.Owner.IsActive;
    }

    /// <summary>A body counts as present when a human owns it or the computer fills it.</summary>
    private bool IsControlled(SumoPlayer player)
    {
        return IsOwned(player) || (_aiEnabled && player != null && !IsOwned(player));
    }

    private void RefreshMatch()
    {
        MatchActive.Value = IsControlled(Blue) && IsControlled(Orange);
    }

    // ---------------------------------------------------------------- computer opponent

    /// <summary>
    /// The server can drive whichever body has no human owner, so one person can practise
    /// alone. A real client always wins the slot back when it connects.
    /// </summary>
    public void ServerSetAi(bool enabled)
    {
        if (!IsServerInitialized) return;
        if (!enabled && _aiEnabled)
        {
            SumoPlayer ai = AiPlayer();
            if (ai != null && ai.IsFalling && !ai.FallReported && (RoundPhase)Phase.Value == RoundPhase.Fight)
                ScoreFall(ai, TimeManager.TicksToTime());
        }
        _aiEnabled = enabled;
        AiOn.Value = enabled;
        RefreshMatch();
        ServerLog(enabled ? "Computer opponent ON." : "Computer opponent OFF.");
    }

    private SumoPlayer AiPlayer()
    {
        if (!_aiEnabled) return null;
        if (!IsOwned(Blue)) return Blue;
        if (!IsOwned(Orange)) return Orange;
        return null;
    }

    private void ServerAiStep(float dt)
    {
        SumoPlayer ai = AiPlayer();
        if (ai == null || ai.IsFalling) return;
        SumoPlayer target = Opponent(ai);
        if (target == null) return;

        double now = TimeManager.TicksToTime();
        if (now >= _aiReactAt)
        {
            // A human cannot react instantly, so the computer re-decides on a short delay
            // with some jitter instead of every tick. That is what makes it beatable.
            _aiReactAt = now + 0.16 + Random.value * 0.14;

            Vector2 toTarget = target.Flat - ai.Flat;
            Vector2 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.up;

            // Do not walk off the edge while chasing.
            float edge = ai.Flat.magnitude;
            if (edge > SumoArena.Radius - 1.8f)
                direction = Vector2.Lerp(direction, -ai.Flat.normalized, 0.85f).normalized;

            // A small aim error keeps it from steering perfectly.
            float error = (Random.value - 0.5f) * 0.35f;
            float cos = Mathf.Cos(error);
            float sin = Mathf.Sin(error);
            _aiSteer = new Vector2(direction.x * cos - direction.y * sin,
                                  direction.x * sin + direction.y * cos);

            if (now >= _aiDashAt && toTarget.magnitude < 2.2f && edge < SumoArena.Radius - 1.6f)
            {
                _aiDashAt = now + 2.4;
                ai.ServerAiDash();
            }
        }

        ai.ServerSetAiInput(_aiSteer * 0.9f);
    }

    // ---------------------------------------------------------------- server tick

    private void OnTick()
    {
        if (!IsServerInitialized) return;

        // Offline practice can be paused: when the host is alone the menu freezes the match,
        // and every timer is shifted by the paused time so the round resumes exactly where it
        // stopped. With a guest connected the world keeps running (you cannot pause a server).
        if (SumoMenu.Paused && NetworkManager.ServerManager.Clients.Count <= 1)
        {
            if (_pausedAt == 0) _pausedAt = TimeManager.TicksToTime();
            return;
        }
        if (_pausedAt != 0)
        {
            double paused = TimeManager.TicksToTime() - _pausedAt;
            _phaseEndsAt += paused;
            _aiDashAt += paused;
            _aiReactAt += paused;
            _resetAt += paused;
            _pausedAt = 0;
        }

        EnsureHostOwnership();

        if (!MatchActive.Value || !IsControlled(Blue) || !IsControlled(Orange))
        {
            if (MatchActive.Value) MatchActive.Value = false;
            if (Phase.Value != (int)RoundPhase.Waiting)
            {
                Phase.Value = (int)RoundPhase.Waiting;
                Countdown.Value = -1;
            }
            return;
        }

        double now = TimeManager.TicksToTime();
        float dt = (float)TimeManager.TickDelta;
        switch ((RoundPhase)Phase.Value)
        {
            case RoundPhase.Waiting:
                BeginCountdown(now);
                break;
            case RoundPhase.Countdown:
                UpdateCountdown(now);
                break;
            case RoundPhase.Fight:
                TickFight(dt, now);
                break;
            case RoundPhase.Goal:
                AnimateFalling(dt);
                if (now >= _phaseEndsAt) BeginCountdown(now);
                break;
            case RoundPhase.MatchOver:
                AnimateFalling(dt);
                if (_autoReset && now >= _resetAt) ServerResetMatch();
                break;
        }
    }

    private void BeginCountdown(double now)
    {
        // If players changed during the winner screen the reset may have been skipped, so a
        // new round must not start with the old winner and 5 points still set.
        if (!string.IsNullOrEmpty(Winner.Value)
            || BlueScore.Value >= SumoArena.WinningScore
            || OrangeScore.Value >= SumoArena.WinningScore)
            ServerResetMatch();

        ResetPositions();
        Countdown.Value = 3;
        _phaseEndsAt = now + 1.6;
        Phase.Value = (int)RoundPhase.Countdown;
    }

    private void UpdateCountdown(double now)
    {
        double remaining = _phaseEndsAt - now;
        if (remaining > 0)
        {
            Countdown.Value = Mathf.Clamp(Mathf.CeilToInt((float)remaining / 0.55f), 1, 3);
            return;
        }
        Countdown.Value = 0;
        if (now >= _phaseEndsAt + 0.3)
        {
            Countdown.Value = -1;
            Phase.Value = (int)RoundPhase.Fight;
        }
    }

    private void TickFight(float dt, double now)
    {
        ServerAiStep(dt);

        if (Blue.IsFalling) Blue.ServerFallStep(dt); else Blue.ServerStep(dt);
        if (Orange.IsFalling) Orange.ServerFallStep(dt); else Orange.ServerStep(dt);

        ResolveCollision();

        bool blueDown = IsDown(Blue);
        bool orangeDown = IsDown(Orange);
        if (blueDown && orangeDown)
        {
            // Both fell in the same tick: no point, replay the round.
            Blue.MarkFallReported();
            Orange.MarkFallReported();
            _phaseEndsAt = now + 1.3;
            Phase.Value = (int)RoundPhase.Goal;
            return;
        }
        CheckFall(Blue, now);
        CheckFall(Orange, now);
    }

    private void AnimateFalling(float dt)
    {
        if (Blue != null && Blue.IsFalling) Blue.ServerFallStep(dt);
        if (Orange != null && Orange.IsFalling) Orange.ServerFallStep(dt);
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
        // FishNet warns (and the ownership message can arrive before the objects exist on that
        // client) when a body is given before the connection loaded its start scenes. The
        // server-side view of the connection is the one FishNet checks, so use that.
        if (NetworkManager.ServerManager.Clients.TryGetValue(host.ClientId, out NetworkConnection serverView)
            && !serverView.LoadedStartScenes(true))
            return;
        AssignFree(host);
    }

    private void ResolveCollision()
    {
        if (Blue.IsFalling || Orange.IsFalling) return;
        Vector2 delta = Orange.Flat - Blue.Flat;
        float distance = delta.magnitude;
        float contact = SumoArena.PlayerRadius * 3.0f;
        if (distance < 0.0001f || distance >= contact) return;

        Vector2 normal = delta / distance;
        float overlap = contact - distance;
        Blue.ServerNudge(-normal * (overlap * 0.5f));
        Orange.ServerNudge(normal * (overlap * 0.5f));

        float closing = Vector2.Dot(Blue.Velocity - Orange.Velocity, normal);
        if (closing <= 0f) return;
        Blue.ServerAddVelocity(-normal * closing * 0.45f);
        Orange.ServerAddVelocity(normal * closing * 0.45f);
        double now = TimeManager.TicksToTime();
        if (now >= _nextImpactAt)
        {
            _nextImpactAt = now + 0.1;
            RpcImpact(Mathf.Clamp(closing / 8f, 0.25f, 1f), (Blue.Flat + Orange.Flat) * 0.5f);
        }
    }

    [ObserversRpc]
    private void RpcImpact(float strength, Vector2 at)
    {
        SumoCamera.Shake(strength);
        SumoSfx.Hit(strength);
        if (Blue != null && Vector2.Distance(Blue.Flat, at) < 2.5f) Blue.ClientPunch();
        if (Orange != null && Vector2.Distance(Orange.Flat, at) < 2.5f) Orange.ClientPunch();
    }

    private static bool IsDown(SumoPlayer player)
    {
        return player != null && player.IsFalling && !player.FallReported
            && player.transform.position.y <= SumoArena.FallY;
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
        if (Phase.Value != (int)RoundPhase.Fight) return;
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
            Phase.Value = (int)RoundPhase.MatchOver;
            _autoReset = true;
            _resetAt = now + 5;
            ServerLog($"{Winner.Value} WINS {BlueScore.Value}:{OrangeScore.Value}. Reset in 5 s.");
        }
        else
        {
            _phaseEndsAt = now + 1.3;
            Phase.Value = (int)RoundPhase.Goal;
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
        _autoReset = false;
        Countdown.Value = -1;
        ResetPositions();
        MatchActive.Value = IsControlled(Blue) && IsControlled(Orange);
        Phase.Value = (int)RoundPhase.Waiting;
        ServerLog("Match reset. First to 5 wins.");
    }

    public void ServerKick(int slot)
    {
        if (!IsServerInitialized) return;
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
