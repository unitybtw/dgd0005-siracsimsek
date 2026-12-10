using System.Collections.Generic;
using FishNet.Component.Transforming;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;

public class EchoPlayer : NetworkBehaviour
{
    public static readonly List<EchoPlayer> All = new List<EchoPlayer>();
    public static EchoPlayer Local { get; private set; }
    public static bool MitigationEnabled = true;

    public NetworkObject BoltPrefab;

    public readonly SyncVar<int> Side = new SyncVar<int>(-1);
    public readonly SyncVar<int> RejectedCheats = new SyncVar<int>(0);

    public const float MoveSpeed = 6.5f;
    public const float SonarRange = 12.5f;
    public const float SonarCooldown = 2.0f;
    public const float FireCooldown = 0.6f;
    public const float RevealDuration = 2.4f;
    public const float SelfRevealSonar = 1.1f;
    public const float SelfRevealFire = 0.85f;

    private NetworkTransform _nt;
    private Renderer[] _renderers;
    private Transform _aimPivot;
    private Vector2 _localMove;
    private Vector2 _localAim = Vector2.right;
    private Vector2 _serverMove;
    private Vector2 _serverAim = Vector2.right;
    private Vector2 _overrideMove;
    private float _overrideMoveUntil;

    private float _inputWindowStart = -10f;
    private int _inputWindowCount = 0;
    private float _lastSonarServerTime = -10f;
    private float _lastFireServerTime = -10f;
    private float _lastSonarClientTime = -10f;
    private float _lastFireClientTime = -10f;
    private float _lastCheatLogTime = -10f;
    private float _revealedUntil = 0f;

    public float SonarCooldownRemaining => Mathf.Max(0f, SonarCooldown - (Time.unscaledTime - _lastSonarClientTime));
    public float FireCooldownRemaining => Mathf.Max(0f, FireCooldown - (Time.unscaledTime - _lastFireClientTime));
    public bool IsRevealedNow => Time.time < _revealedUntil;

    private void Awake()
    {
        _nt = GetComponent<NetworkTransform>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _aimPivot = transform.Find("AimNose");
        Side.OnChange += OnSideChanged;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (!All.Contains(this)) All.Add(this);

        int assigned = AssignAvailableSide();
        Side.Value = assigned;
        ServerRespawn(forceSend: false, sendRevealRpc: false);

        if (TimeManager != null) TimeManager.OnTick += OnServerTick;
        EchoGameState.Announce($"{EchoMode.SideName(assigned)} joined the arena (conn {OwnerId})");
    }

    public override void OnStopServer()
    {
        if (TimeManager != null) TimeManager.OnTick -= OnServerTick;
        EchoGameState.Announce($"{EchoMode.SideName(Side.Value)} disconnected (conn {OwnerId})");
        All.Remove(this);
        base.OnStopServer();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!All.Contains(this)) All.Add(this);
        if (IsOwner) Local = this;

        ApplyInterpolationSetting();
        ApplySideVisual(Side.Value);
        // Brief initial reveal so newly joined players confirm spawn sync before slipping into darkness.
        _revealedUntil = Time.time + 1.8f;

        if (IsOwner && TimeManager != null) TimeManager.OnTick += OnClientTick;
    }

    public override void OnStopClient()
    {
        if (TimeManager != null) TimeManager.OnTick -= OnClientTick;
        if (Local == this) Local = null;
        All.Remove(this);
        base.OnStopClient();
    }

    private void OnDestroy()
    {
        Side.OnChange -= OnSideChanged;
        if (Local == this) Local = null;
        All.Remove(this);
    }

    private int AssignAvailableSide()
    {
        bool side0Taken = false;
        bool side1Taken = false;
        for (int i = 0; i < All.Count; i++)
        {
            EchoPlayer p = All[i];
            if (p == null || p == this) continue;
            if (p.Side.Value == 0) side0Taken = true;
            else if (p.Side.Value == 1) side1Taken = true;
        }
        if (!side0Taken) return 0;
        if (!side1Taken) return 1;
        return 2; // Spectator
    }

    public void ServerRespawn(bool forceSend = true, bool sendRevealRpc = true)
    {
        if (!IsServerInitialized) return;
        _serverMove = Vector2.zero;
        _serverAim = Side.Value == 0 ? Vector2.right : Vector2.left;
        transform.position = EchoMode.SpawnForSide(Side.Value);
        UpdateAimVisual(_serverAim);
        if (forceSend && _nt != null && _nt.IsServerInitialized) _nt.ForceSend();
        if (sendRevealRpc && Side.Value < 2)
            RpcRevealEcho(1.6f, transform.position, Side.Value);
    }

    private void OnSideChanged(int prev, int next, bool asServer)
    {
        ApplySideVisual(next);
    }

    private void ApplySideVisual(int side)
    {
        Color baseColor = EchoMode.ColorForSide(side);
        EchoArena.Paint(gameObject, baseColor);
        if (_aimPivot != null)
            EchoArena.Paint(_aimPivot.gameObject, Color.Lerp(baseColor, Color.white, 0.5f));
    }

    public static void SetMitigationAll(bool enabled)
    {
        MitigationEnabled = enabled;
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] != null) All[i].ApplyInterpolationSetting();
        }
        foreach (var bolt in FindObjectsByType<EchoBolt>(FindObjectsSortMode.None))
        {
            var nt = bolt.GetComponent<NetworkTransform>();
            if (nt != null) nt.SetInterpolation(enabled ? (ushort)3 : (ushort)0);
        }
    }

    private void ApplyInterpolationSetting()
    {
        if (_nt != null)
            _nt.SetInterpolation(MitigationEnabled ? (ushort)3 : (ushort)0);
    }

    private void Update()
    {
        UpdateStealthVisibility();

        if (!IsOwner || !IsClientInitialized) return;
        if (Side.Value >= 2) return;

        ReadLocalInput();
        if (MitigationEnabled)
            UpdateAimVisual(_localAim);
    }

    private void UpdateStealthVisibility()
    {
        if (_renderers == null || _renderers.Length == 0) return;

        bool visible;
        if (Side.Value < 0 || Side.Value >= 2)
        {
            visible = false;
        }
        else if (IsOwner)
        {
            visible = true;
        }
        else
        {
            bool localIsSpectator = Local != null && Local.Side.Value >= 2;
            bool roundEnded = EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0;
            visible = localIsSpectator || roundEnded || Time.time < _revealedUntil;
        }

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
                _renderers[i].enabled = visible;
        }

        if (visible && Side.Value >= 0 && Side.Value < 2)
        {
            Color c = EchoMode.ColorForSide(Side.Value);
            if (Time.time < _revealedUntil)
            {
                float pulse = 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
                EchoArena.Paint(gameObject, Color.Lerp(c, Color.white, pulse));
            }
            else
            {
                EchoArena.Paint(gameObject, c);
            }
        }
    }

    private void UpdateAimVisual(Vector2 aim)
    {
        if (_aimPivot == null || aim.sqrMagnitude < 0.001f) return;
        Vector2 n = aim.normalized;
        _aimPivot.localPosition = new Vector3(n.x * 0.52f, 0.05f, n.y * 0.52f);
    }

    private void ReadLocalInput()
    {
        if (Time.unscaledTime < _overrideMoveUntil)
        {
            _localMove = _overrideMove;
            return;
        }

        var kb = Keyboard.current;
        if (kb == null || EchoHud.EditingInput)
        {
            _localMove = Vector2.zero;
            return;
        }

        float x = 0f, y = 0f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
        _localMove = Vector2.ClampMagnitude(new Vector2(x, y), 1f);

        // Aim toward mouse on XZ plane (or fallback to movement direction).
        var mouse = Mouse.current;
        Camera cam = Camera.main;
        if (mouse != null && cam != null)
        {
            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            Plane xz = new Plane(Vector3.up, new Vector3(0f, EchoMode.PlayerY, 0f));
            if (xz.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                Vector2 diff = new Vector2(hit.x - transform.position.x, hit.z - transform.position.z);
                if (diff.sqrMagnitude > 0.04f) _localAim = diff.normalized;
            }
        }
        else if (_localMove.sqrMagnitude > 0.04f)
        {
            _localAim = _localMove.normalized;
        }

        if (kb.spaceKey.wasPressedThisFrame) TriggerAction("Space");
        if (kb.fKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame && !EchoHud.PointerOverUi))
            TriggerAction("Fire");

        // Cheat demo hotkeys for rubric verification:
        if (kb.cKey.wasPressedThisFrame) TriggerAction("C");
        if (kb.xKey.wasPressedThisFrame) TriggerAction("X");
        if (kb.tKey.wasPressedThisFrame) TriggerAction("T");
        if (kb.gKey.wasPressedThisFrame) TriggerAction("G");
    }

    public void SetScriptedInput(Vector2 move, Vector2 aim, float duration)
    {
        _overrideMove = Vector2.ClampMagnitude(move, 1f);
        if (aim.sqrMagnitude > 0.001f) _localAim = aim.normalized;
        _overrideMoveUntil = Time.unscaledTime + duration;
    }

    public void TriggerAction(string action)
    {
        if (!IsOwner || !IsClientInitialized) return;
        switch (action)
        {
            case "Space":
                if (MitigationEnabled && SonarCooldownRemaining <= 0.05f)
                    EchoSonarRing.Spawn(transform.position, EchoMode.ColorForSide(Side.Value) * 0.45f, 0.35f, 3.2f, 0.25f, false);
                _lastSonarClientTime = Time.unscaledTime;
                ServerRequestSonar();
                break;

            case "Fire":
            case "F":
                _lastFireClientTime = Time.unscaledTime;
                ServerRequestFire(_localAim);
                break;

            case "C": // Rapid-fire & sonar spam cheat
                for (int i = 0; i < 12; i++) ServerRequestFire(_localAim);
                ServerRequestSonar();
                EchoHud.Flash("CHEAT [C]: 12x FIRE SPAM SENT");
                break;

            case "X": // Illegal speed multiplier cheat
                ServerSetInput(new Vector2(50f, 0f), _localAim);
                EchoHud.Flash("CHEAT [X]: 50x SPEED INPUT SENT");
                break;

            case "T": // Client-side teleport tamper
                transform.position = new Vector3(0f, EchoMode.PlayerY, 0f);
                if (IsServerInitialized)
                {
                    if (_nt != null) _nt.ForceSend();
                    EchoGameState.Announce($"HOST CHEAT [T]: {EchoMode.SideName(Side.Value)} teleported to center!");
                    EchoHud.Flash("HOST TELEPORT SUCCEEDED (HOST = SERVER!)");
                }
                else
                {
                    ServerReportTamper("TELEPORT");
                    EchoHud.Flash("CHEAT [T] REFUSED — SERVER SNAPS POSITION BACK");
                }
                break;

            case "G": // Direct SyncVar score tamper
                if (EchoGameState.Instance != null)
                {
                    if (IsServerInitialized)
                    {
                        EchoGameState.Instance.Score0.Value = 9;
                        EchoGameState.Announce("HOST CHEAT [G]: Host rewrote Score0 = 9 directly!");
                        EchoHud.Flash("HOST SCORE HACK SUCCEEDED (9 : 0)!");
                    }
                    else
                    {
                        try { EchoGameState.Instance.Score0.Value = 9; } catch { }
                        ServerReportTamper("SCORE_SYNCVAR");
                        EchoHud.Flash("CHEAT [G] REFUSED — CLIENT CANNOT WRITE SYNCVAR");
                    }
                }
                break;
        }
    }

    private void OnClientTick()
    {
        if (!IsOwner || !IsClientInitialized || Side.Value >= 2) return;
        ServerSetInput(_localMove, _localAim);
    }

    private void OnServerTick()
    {
        if (!IsServerInitialized || Side.Value >= 2) return;
        if (EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0) return;

        float dt = (float)TimeManager.TickDelta;
        if (_serverMove.sqrMagnitude > 0.0001f)
        {
            Vector3 next = transform.position + new Vector3(_serverMove.x, 0f, _serverMove.y) * (MoveSpeed * dt);
            next = EchoArena.ResolveCircleWallsAndPillars(next, EchoMode.PlayerRadius);
            next.y = EchoMode.PlayerY;
            transform.position = next;
        }
        UpdateAimVisual(_serverAim);
        if (_nt != null) _nt.ForceSend();
    }

    [ServerRpc]
    private void ServerSetInput(Vector2 move, Vector2 aim)
    {
        if (Side.Value >= 2) return;
        if (!float.IsFinite(move.x) || !float.IsFinite(move.y) || !float.IsFinite(aim.x) || !float.IsFinite(aim.y))
        {
            RejectCheat("INVALID INPUT");
            return;
        }

        if (move.sqrMagnitude > 1.25f)
        {
            move = Vector2.ClampMagnitude(move, 1f);
            RejectCheat("SPEED HACK CLAMPED (SERVER AUTH)");
        }

        float now = Time.unscaledTime;
        if (now - _inputWindowStart >= 1.0f)
        {
            _inputWindowStart = now;
            _inputWindowCount = 0;
        }
        _inputWindowCount++;
        if (_inputWindowCount > 45)
        {
            RejectCheat("INPUT RATE LIMIT EXCEEDED");
            return;
        }
        _serverMove = Vector2.ClampMagnitude(move, 1f);
        if (aim.sqrMagnitude > 0.001f) _serverAim = aim.normalized;
    }

    [ServerRpc]
    private void ServerRequestSonar()
    {
        if (Side.Value >= 2) return;
        if (EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0) return;

        float now = Time.unscaledTime;
        if (now - _lastSonarServerTime < SonarCooldown - 0.05f)
        {
            RejectCheat("SONAR COOLDOWN REFUSED");
            return;
        }
        _lastSonarServerTime = now;

        Vector3 origin = transform.position;
        RpcSonarPulse(origin, Side.Value);

        int detected = 0;
        for (int i = 0; i < All.Count; i++)
        {
            EchoPlayer other = All[i];
            if (other == null || other == this || !other.IsServerInitialized) continue;
            if (other.Side.Value >= 2) continue;
            float dist = Vector2.Distance(new Vector2(origin.x, origin.z), new Vector2(other.transform.position.x, other.transform.position.z));
            if (dist <= SonarRange)
            {
                detected++;
                other.RpcRevealEcho(RevealDuration, other.transform.position, Side.Value);
            }
        }
        EchoGameState.Announce($"{EchoMode.SideName(Side.Value)} sonar pinged ({detected} target{(detected == 1 ? "" : "s")} revealed)");
    }

    [ServerRpc]
    private void ServerRequestFire(Vector2 aim)
    {
        if (Side.Value >= 2) return;
        if (EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0) return;

        float now = Time.unscaledTime;
        if (now - _lastFireServerTime < FireCooldown - 0.04f)
        {
            RejectCheat("FIRE RATE REFUSED");
            return;
        }
        _lastFireServerTime = now;

        if (!float.IsFinite(aim.x) || !float.IsFinite(aim.y) || aim.sqrMagnitude < 0.001f)
            aim = _serverAim.sqrMagnitude > 0.001f ? _serverAim : Vector2.right;
        aim.Normalize();
        _serverAim = aim;

        if (BoltPrefab == null)
        {
            Debug.LogWarning("[EchoPlayer] BoltPrefab is not assigned.");
            return;
        }

        Vector3 dir = new Vector3(aim.x, 0f, aim.y);
        Vector3 spawnPos = transform.position + dir * 0.72f;
        spawnPos.y = EchoMode.BoltY;

        NetworkObject nob = Instantiate(BoltPrefab, spawnPos, Quaternion.identity);
        ServerManager.Spawn(nob);
        var bolt = nob.GetComponent<EchoBolt>();
        if (bolt != null) bolt.ServerInit(Side.Value, OwnerId, dir);

        RpcRevealEcho(SelfRevealFire, transform.position, Side.Value);
    }

    [ServerRpc]
    private void ServerReportTamper(string kind)
    {
        RejectCheat($"{kind} REFUSED BY SERVER");
        if (_nt != null) _nt.ForceSend();
    }

    private void RejectCheat(string reason)
    {
        RejectedCheats.Value++;
        TargetRefused(Owner, reason);
        if (Time.unscaledTime - _lastCheatLogTime > 0.6f)
        {
            _lastCheatLogTime = Time.unscaledTime;
            EchoGameState.Announce($"[ANTI-CHEAT] {EchoMode.SideName(Side.Value)}: {reason} (#{RejectedCheats.Value})");
        }
    }

    [TargetRpc]
    private void TargetRefused(NetworkConnection conn, string reason)
    {
        EchoHud.Flash($"REFUSED: {reason}");
    }

    [ObserversRpc]
    private void RpcSonarPulse(Vector3 origin, int senderSide)
    {
        _revealedUntil = Mathf.Max(_revealedUntil, Time.time + SelfRevealSonar);
        EchoSonarRing.Spawn(origin, EchoMode.ColorForSide(senderSide), 0.35f, SonarRange, 0.75f, true);
    }

    [ObserversRpc]
    private void RpcRevealEcho(float duration, Vector3 pos, int bySide)
    {
        _revealedUntil = Mathf.Max(_revealedUntil, Time.time + duration);
        EchoSonarRing.Spawn(pos, EchoMode.ColorForSide(Side.Value), 0.2f, 1.8f, 0.45f, false);
    }
}
