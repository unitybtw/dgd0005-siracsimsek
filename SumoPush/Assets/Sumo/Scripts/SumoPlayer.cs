using FishNet.Connection;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// One sumo body. The server owns the simulation: clients only send an input axis and a
/// dash request, so position, knockback and falls can never be set by a client.
/// </summary>
public class SumoPlayer : NetworkBehaviour
{
    [Tooltip("0 = BLUE, 1 = ORANGE. Scene objects have a fixed slot.")]
    public int slot;
    public Renderer bodyRenderer;
    public NetworkTransform networkTransform;

    private Vector2 _input;
    private Vector2 _velocity;
    private double _dashReadyAt;
    private double _dashUntil;
    private bool _falling;
    private bool _fallReported;
    private float _fallSpeed;
    private uint? _sentForTick;
    private MaterialPropertyBlock _paint;

    public int Slot => slot;
    public bool IsFalling => _falling;
    public Vector2 Flat => new Vector2(transform.position.x, transform.position.z);
    public Vector2 Velocity => _velocity;
    private SumoGame Game => SumoGame.Instance;
    private Vector3 SpawnPoint => slot == 0 ? SumoArena.BlueSpawn : SumoArena.OrangeSpawn;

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
        ServerPlace(SpawnPoint);
        Game?.RegisterPlayer(this);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        Paint();
        if (IsOwner) SumoHud.LocalPlayer = this;
    }

    public override void OnStopClient()
    {
        if (SumoHud.LocalPlayer == this) SumoHud.LocalPlayer = null;
        base.OnStopClient();
    }

    public override void OnOwnershipClient(NetworkConnection prevOwner)
    {
        base.OnOwnershipClient(prevOwner);
        if (IsOwner)
            SumoHud.LocalPlayer = this;
        else if (SumoHud.LocalPlayer == this)
            SumoHud.LocalPlayer = null;
    }

    private void Update()
    {
        if (!IsOwner || slot >= 2 || SumoBot.Active) return;
        var kb = Keyboard.current;
        if (kb == null || SumoHud.EditingAddress) return;
        if (kb.spaceKey.wasPressedThisFrame) ServerDash();
        if (kb.digit1Key.wasPressedThisFrame) ServerCheatScore();
        if (kb.digit2Key.wasPressedThisFrame) ServerCheatPush();
        if (kb.digit3Key.wasPressedThisFrame) ServerCheatSpeed();
    }

    private void OnTick()
    {
        if (!IsOwner || slot >= 2 || SumoBot.Active) return;
        var kb = Keyboard.current;
        if (kb == null || SumoHud.EditingAddress) return;
        if (_sentForTick == TimeManager.LocalTick) return;
        float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
        ServerInput(new Vector2(x, y));
        _sentForTick = TimeManager.LocalTick;
    }

    // ---------------------------------------------------------------- server simulation

    public void ServerStep(float dt)
    {
        if (_falling) return;
        double now = TimeManager.TicksToTime();
        bool dashing = now < _dashUntil;
        float maxSpeed = dashing ? 12f : 6f;

        _velocity += _input * 30f * dt;
        if (_velocity.magnitude > maxSpeed)
            _velocity = _velocity.normalized * maxSpeed;
        _velocity = Vector2.MoveTowards(_velocity, Vector2.zero, 2.2f * dt);

        Vector2 flat = Flat + _velocity * dt;
        if (flat.magnitude > SumoArena.Radius - SumoArena.PlayerRadius * 0.5f)
        {
            BeginFall();
            return;
        }
        transform.position = new Vector3(flat.x, SumoArena.SpawnY, flat.y);
    }

    public void ServerFallStep(float dt)
    {
        if (!_falling) return;
        _fallSpeed += 22f * dt;
        transform.position += new Vector3(_velocity.x, -_fallSpeed, _velocity.y) * dt;
        _velocity = Vector2.MoveTowards(_velocity, Vector2.zero, 1.5f * dt);
    }

    public void ServerNudge(Vector2 delta)
    {
        Vector2 flat = Flat + delta;
        transform.position = new Vector3(flat.x, transform.position.y, flat.y);
    }

    public void ServerAddVelocity(Vector2 delta) => _velocity += delta;

    public void MarkFallReported() => _fallReported = true;
    public bool FallReported => _fallReported;

    public void ServerPlace(Vector3 position)
    {
        _input = Vector2.zero;
        _velocity = Vector2.zero;
        _dashUntil = 0;
        _falling = false;
        _fallReported = false;
        _fallSpeed = 0;
        transform.position = position;
        if (networkTransform != null)
        {
            networkTransform.Teleport();
            networkTransform.ForceSend();
        }
    }

    private void BeginFall()
    {
        _falling = true;
        _fallSpeed = 0;
        _velocity *= 0.4f;
    }

    // ---------------------------------------------------------------- client requests

    [ServerRpc]
    private void ServerInput(Vector2 input)
    {
        if (slot >= 2 || _falling) return;
        if (float.IsNaN(input.x) || float.IsNaN(input.y) || float.IsInfinity(input.x) || float.IsInfinity(input.y))
            return;
        float magnitude = input.magnitude;
        if (magnitude > 1.05f)
        {
            input = Vector2.ClampMagnitude(input, 1f);
            Game?.ServerCheatRefused(Owner, $"input x{magnitude:0.0} clamped to x1 (speed stays 6 m/s)");
        }
        _input = input;
    }

    [ServerRpc]
    private void ServerDash()
    {
        if (slot >= 2 || _falling) return;
        double now = TimeManager.TicksToTime();
        if (now < _dashReadyAt)
        {
            TargetToast(Owner, "DASH RECHARGING");
            return;
        }
        _dashReadyAt = now + 1.2;
        _dashUntil = now + 0.25;
        Vector2 direction = _input.sqrMagnitude > 0.01f ? _input.normalized : TowardOpponent();
        _velocity = direction * 10.5f;
    }

    [ServerRpc]
    private void ServerCheatScore()
    {
        // The client never owns the score, so there is nothing to accept here.
        Game?.ServerCheatRefused(Owner, "tried to add a point (score is server-authoritative)");
    }

    [ServerRpc]
    private void ServerCheatPush()
    {
        SumoPlayer other = Game != null ? Game.Opponent(this) : null;
        float distance = other != null ? Vector2.Distance(Flat, other.Flat) : 99f;
        if (other == null || distance > 1.8f)
        {
            Game?.ServerCheatRefused(Owner, $"claimed a push from {distance:0.0} m (server allows 1.8 m)");
            return;
        }
        // Close enough to be a legal push, so the server performs it itself.
        other.ServerAddVelocity((other.Flat - Flat).normalized * 6f);
    }

    [ServerRpc]
    private void ServerCheatSpeed()
    {
        // Pretend the client sent a hacked 10x axis. The server clamps it in ServerStep.
        _input = new Vector2(10f, 10f);
        Game?.ServerCheatRefused(Owner, "tried 10x speed (server clamps velocity to 6 m/s)");
    }

    [ServerRpc]
    private void ServerHostReset()
    {
        if (!IsHostOwner)
        {
            Game?.ServerHostOnlyRefused(Owner, "reset match");
            return;
        }
        Game?.ServerResetMatch();
    }

    [ServerRpc]
    private void ServerHostKick()
    {
        if (!IsHostOwner)
        {
            Game?.ServerHostOnlyRefused(Owner, "kick a player");
            return;
        }
        Game?.ServerKick(1 - slot);
    }

    public void RequestHostReset() => ServerHostReset();
    public void RequestHostKick() => ServerHostKick();
    public void RequestInput(Vector2 input) => ServerInput(input);

    public void RequestCheatScore() => ServerCheatScore();
    public void RequestCheatPush() => ServerCheatPush();
    public void RequestCheatSpeed() => ServerCheatSpeed();

    private bool IsHostOwner => Owner != null && Owner.IsActive && Owner.IsLocalClient;

    [TargetRpc]
    private void TargetToast(NetworkConnection target, string message) => SumoHud.Flash(message);

    private Vector2 TowardOpponent()
    {
        SumoPlayer other = Game != null ? Game.Opponent(this) : null;
        if (other == null) return Vector2.up;
        Vector2 delta = other.Flat - Flat;
        return delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.up;
    }

    private void Paint()
    {
        if (bodyRenderer == null) return;
        _paint ??= new MaterialPropertyBlock();
        bodyRenderer.GetPropertyBlock(_paint);
        Color color = SumoArena.SlotColor(slot);
        _paint.SetColor("_BaseColor", color);
        _paint.SetColor("_Color", color);
        bodyRenderer.SetPropertyBlock(_paint);
    }
}
