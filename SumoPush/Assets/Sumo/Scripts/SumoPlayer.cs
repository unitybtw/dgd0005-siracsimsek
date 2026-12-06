using FishNet.Connection;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// One sumo body. The server owns the simulation: clients only send an input axis and a
/// dash request, so position, knockback and falls can never be set by a client.
/// The rotation/squash animation is local presentation only and is never synchronized.
/// </summary>
public class SumoPlayer : NetworkBehaviour
{
    [Tooltip("0 = BLUE, 1 = ORANGE. Scene objects have a fixed slot.")]
    public int slot;
    public Renderer bodyRenderer;
    public Renderer[] modelRenderers;
    public Transform modelRoot;
    public NetworkTransform networkTransform;
    public TrailRenderer trail;

    private Vector2 _input;
    private Vector2 _velocity;
    private double _dashReadyAt;
    private double _dashUntil;
    private bool _falling;
    private bool _fallReported;
    private float _fallSpeed;
    private uint? _sentForTick;
    private MaterialPropertyBlock _paint;

    private Vector3 _lastPosition;
    private float _speed;
    private float _squash;
    private float _dashReadyAtLocal;
    private Vector3 _modelBaseLocal;
    private Vector2 _predictedFlat;
    private Vector2 _predictedVelocity;
    private float _predictedDashUntil;
    private bool _predicting;

    public int Slot => slot;
    public bool IsFalling => _falling;
    public Vector2 Flat => new Vector2(transform.position.x, transform.position.z);
    public Vector2 Velocity => _velocity;
    /// <summary>0..1 fill for the local dash meter. Only meaningful for the owner.</summary>
    public float DashReady01 => 1f - Mathf.Clamp01((_dashReadyAtLocal - Time.time) / SumoArena.DashCooldown);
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
        if (modelRoot != null) _modelBaseLocal = modelRoot.localPosition;
        if (IsOwner) SumoHud.LocalPlayer = this;
    }

    public override void OnStopClient()
    {
        if (SumoHud.LocalPlayer == this) SumoHud.LocalPlayer = null;
        StopPredicting();
        base.OnStopClient();
    }

    public override void OnOwnershipClient(NetworkConnection prevOwner)
    {
        base.OnOwnershipClient(prevOwner);
        if (IsOwner)
        {
            SumoHud.LocalPlayer = this;
        }
        else
        {
            if (SumoHud.LocalPlayer == this) SumoHud.LocalPlayer = null;
            StopPredicting();
        }
    }

    private void Update()
    {
        if (IsOwner) PredictLocal(Time.deltaTime);
        AnimateVisuals();

        if (!IsOwner || slot >= 2 || SumoBot.Active) return;
        var kb = Keyboard.current;
        if (kb == null || SumoHud.EditingAddress || SumoMenu.Paused) return;
        if (kb.spaceKey.wasPressedThisFrame) ServerDash();
        if (kb.digit1Key.wasPressedThisFrame) ServerCheatScore();
        if (kb.digit2Key.wasPressedThisFrame) ServerCheatPush();
        if (kb.digit3Key.wasPressedThisFrame) ServerCheatSpeed();
    }

    private void OnTick()
    {
        if (!IsOwner || slot >= 2 || SumoBot.Active) return;
        if (_sentForTick == TimeManager.LocalTick) return;
        // While paused send a zero axis instead of returning: an early return would leave the
        // server with the last input and keep accelerating the body behind the menu.
        float x = 0f;
        float y = 0f;
        var kb = Keyboard.current;
        if (kb != null && !SumoHud.EditingAddress && !SumoMenu.Paused)
        {
            x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
              - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
              - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
        }
        ServerInput(new Vector2(x, y));
        _sentForTick = TimeManager.LocalTick;
    }

    /// <summary>
    /// Presentation only: lean into the direction of travel and squash while dashing.
    /// Rotation and scale are not synchronized by NetworkTransform, so every screen does
    /// this from its own interpolated positions.
    /// </summary>
    private void AnimateVisuals()
    {
        Vector3 delta = transform.position - _lastPosition;
        _lastPosition = transform.position;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 flat = new Vector3(delta.x, 0f, delta.z);
        _speed = flat.magnitude / dt;

        if (flat.sqrMagnitude > 0.000001f)
        {
            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 10f * dt);
        }

        if (_speed > 7.5f) _squash = Mathf.Max(_squash, 1f);
        _squash = Mathf.MoveTowards(_squash, 0f, dt * 5f);
        float squash = Mathf.Sin(_squash * Mathf.PI);
        transform.localScale = new Vector3(
            0.9f * (1f + 0.22f * squash),
            0.9f * (1f - 0.30f * squash),
            0.9f * (1f + 0.22f * squash));
    }

    /// <summary>
    /// Moves the local model ahead of the server answer, then reconciles softly with the
    /// authoritative position. Only the picture moves: the root position, pushes and falls
    /// stay server-owned.
    /// </summary>
    private void PredictLocal(float dt)
    {
        SumoGame game = SumoGame.Instance;
        bool inFight = game != null && (SumoGame.RoundPhase)game.Phase.Value == SumoGame.RoundPhase.Fight;
        var keyboard = Keyboard.current;
        if (dt <= 0f || !inFight || keyboard == null || SumoHud.EditingAddress || SumoBot.Active
            || SumoMenu.Paused || transform.position.y < SumoArena.SpawnY - 0.4f)
        {
            StopPredicting();
            return;
        }

        if (!_predicting)
        {
            _predicting = true;
            _predictedFlat = Flat;
            _predictedVelocity = Vector2.zero;
            _predictedDashUntil = 0f;
        }

        float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
        Vector2 input = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        if (keyboard.spaceKey.wasPressedThisFrame) _predictedDashUntil = Time.time + 0.25f;

        float maxSpeed = Time.time < _predictedDashUntil ? 12f : SumoArena.MaxSpeed;
        _predictedVelocity += input * SumoArena.Acceleration * dt;
        if (_predictedVelocity.magnitude > maxSpeed)
            _predictedVelocity = _predictedVelocity.normalized * maxSpeed;
        _predictedVelocity = Vector2.MoveTowards(_predictedVelocity, Vector2.zero, SumoArena.Friction * dt);

        Vector2 next = _predictedFlat + _predictedVelocity * dt;
        if (next.magnitude < SumoArena.Radius - SumoArena.PlayerRadius) _predictedFlat = next;

        Vector2 server = Flat;
        if ((_predictedFlat - server).sqrMagnitude > 1.44f) _predictedFlat = server;
        else _predictedFlat = Vector2.Lerp(_predictedFlat, server, Mathf.Clamp01(dt * 3f));

        Vector2 offset = Vector2.ClampMagnitude(_predictedFlat - server, 1.2f);
        if (modelRoot != null)
            modelRoot.localPosition = _modelBaseLocal + transform.InverseTransformDirection(new Vector3(offset.x, 0f, offset.y));
    }

    private void StopPredicting()
    {
        if (!_predicting) return;
        _predicting = false;
        _predictedVelocity = Vector2.zero;
        if (modelRoot != null) modelRoot.localPosition = _modelBaseLocal;
    }

    /// <summary>Called on every client when the server resolves a body-to-body push.</summary>
    public void ClientPunch()
    {
        _squash = 1f;
    }

    // ---------------------------------------------------------------- server simulation

    public void ServerStep(float dt)
    {
        if (_falling) return;
        double now = TimeManager.TicksToTime();
        bool dashing = now < _dashUntil;
        float maxSpeed = dashing ? 12f : SumoArena.MaxSpeed;

        _velocity += _input * SumoArena.Acceleration * dt;
        if (_velocity.magnitude > maxSpeed)
            _velocity = _velocity.normalized * maxSpeed;
        _velocity = Vector2.MoveTowards(_velocity, Vector2.zero, SumoArena.Friction * dt);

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
        _lastPosition = position;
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

    // ---------------------------------------------------------------- computer opponent

    /// <summary>Server-side input for the computer opponent. Never sent by a client.</summary>
    public void ServerSetAiInput(Vector2 input) => _input = Vector2.ClampMagnitude(input, 1f);

    public void ServerAiDash() => TryDash();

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
        if (!TryDash()) TargetToast(Owner, "DASH RECHARGING");
    }

    /// <summary>Server-side dash used by both the input request and the computer opponent.</summary>
    private bool TryDash()
    {
        SumoGame game = Game;
        if (game == null || (SumoGame.RoundPhase)game.Phase.Value != SumoGame.RoundPhase.Fight)
            return false;
        double now = TimeManager.TicksToTime();
        if (now < _dashReadyAt) return false;
        _dashReadyAt = now + SumoArena.DashCooldown;
        _dashUntil = now + 0.25;
        Vector2 direction = _input.sqrMagnitude > 0.01f ? _input.normalized : TowardOpponent();
        _velocity = direction * SumoArena.DashSpeed;
        RpcDash();
        return true;
    }

    [ObserversRpc]
    private void RpcDash()
    {
        _squash = 1f;
        SumoSfx.Dash();
        if (IsOwner) _dashReadyAtLocal = Time.time + SumoArena.DashCooldown;
    }

    [ServerRpc]
    private void ServerCheatScore()
    {
        // The client never owns the score, so there is nothing to accept here.
        Game?.ServerCheatRefused(Owner, "tried to add a point (score is server-authoritative)");
    }

    private double _cheatPushReadyAt;

    [ServerRpc]
    private void ServerCheatPush()
    {
        double now = TimeManager.TicksToTime();
        if (now < _cheatPushReadyAt) return;

        SumoPlayer other = Game != null ? Game.Opponent(this) : null;
        float distance = other != null ? Vector2.Distance(Flat, other.Flat) : 99f;
        if (other == null || distance > 1.8f)
        {
            Game?.ServerCheatRefused(Owner, $"claimed a push from {distance:0.0} m (server allows 1.8 m)");
            return;
        }
        // Close enough to be a legal push, so the server performs it itself.
        _cheatPushReadyAt = now + 1.0;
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

    [ServerRpc]
    private void ServerToggleComputer()
    {
        if (!IsHostOwner)
        {
            Game?.ServerHostOnlyRefused(Owner, "computer opponent");
            return;
        }
        if (Game != null) Game.ServerSetAi(!Game.AiEnabled);
    }

    public void RequestHostReset() => ServerHostReset();
    public void RequestHostKick() => ServerHostKick();
    public void RequestComputer() => ServerToggleComputer();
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
        Color color = SumoArena.SlotColor(slot);
        _paint ??= new MaterialPropertyBlock();
        if (bodyRenderer != null)
        {
            bodyRenderer.GetPropertyBlock(_paint);
            _paint.SetColor("_BaseColor", color);
            _paint.SetColor("_Color", color);
            bodyRenderer.SetPropertyBlock(_paint);
        }
        if (modelRenderers != null)
        {
            foreach (Renderer renderer in modelRenderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_paint);
                _paint.SetColor("_BaseColor", color);
                _paint.SetColor("_Color", color);
                renderer.SetPropertyBlock(_paint);
            }
        }

        if (trail != null)
        {
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            if (trail.material != null)
            {
                trail.material.SetColor("_BaseColor", color);
                trail.material.SetColor("_Color", color);
            }
        }
    }
}
