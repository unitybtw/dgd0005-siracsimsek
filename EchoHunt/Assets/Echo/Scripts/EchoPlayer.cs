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
    public readonly SyncVar<bool> IsBot = new SyncVar<bool>(false);

    public const float MoveSpeed = 6.5f;
    public const float SonarRange = 12.5f;
    public const float SonarCooldown = 2.0f;
    public const float FireCooldown = 0.6f;
    public const float RevealDuration = 2.4f;
    public const float SelfRevealSonar = 1.1f;
    public const float SelfRevealFire = 0.85f;

    private NetworkTransform _nt;
    private Renderer[] _renderers;
    private Light _hunterLight;
    private Transform _visualRoot;
    private Transform _ringSpinner;
    private GameObject _chassisGo;
    private GameObject _coreGo;
    private GameObject _aimNoseGo;
    private GameObject _finLeftGo;
    private GameObject _finRightGo;
    private GameObject _ringGo;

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
    private float _recoil = 0f;
    private Vector3 _lastFramePos;

    // Server-only Stealth Bot AI state
    private Vector3 _botWaypoint;
    private Vector3 _botLastKnownPos;
    private float _botMemoryUntil;
    private float _botNextSonarTime;
    private float _botNextWaypointTime;
    private float _botStrafeDir = 1f;
    private float _botNextStrafeFlip;

    public static bool HasActiveBot
    {
        get
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && All[i].IsBot.Value) return true;
            return false;
        }
    }

    public static void ServerSpawnBot(FishNet.Managing.NetworkManager manager)
    {
        if (manager == null || !manager.IsServerStarted || HasActiveBot) return;
        NetworkObject playerPrefab = null;
        var prefabs = manager.SpawnablePrefabs;
        if (prefabs != null)
        {
            int count = prefabs.GetObjectCount();
            for (int i = 0; i < count; i++)
            {
                NetworkObject candidate = prefabs.GetObject(true, i);
                if (candidate != null && candidate.GetComponent<EchoPlayer>() != null)
                {
                    playerPrefab = candidate;
                    break;
                }
            }
        }
        if (playerPrefab == null) return;

        NetworkObject nob = Instantiate(playerPrefab);
        var bot = nob.GetComponent<EchoPlayer>();
        if (bot != null) bot.IsBot.Value = true;
        manager.ServerManager.Spawn(nob);
    }

    public static void ServerDespawnBots()
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var p = All[i];
            if (p != null && p.IsServerInitialized && p.IsBot.Value)
                p.Despawn();
        }
    }

    public float SonarCooldownRemaining => Mathf.Max(0f, SonarCooldown - (Time.unscaledTime - _lastSonarClientTime));
    public float FireCooldownRemaining => Mathf.Max(0f, FireCooldown - (Time.unscaledTime - _lastFireClientTime));
    public bool IsRevealedNow => Time.time < _revealedUntil;

    private void Awake()
    {
        _nt = GetComponent<NetworkTransform>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _hunterLight = GetComponentInChildren<Light>(true);
        _visualRoot = transform.Find("VisualRoot");
        if (_visualRoot != null)
        {
            _chassisGo = _visualRoot.Find("Chassis")?.gameObject;
            _coreGo = _visualRoot.Find("CoreOrb")?.gameObject;
            _aimNoseGo = _visualRoot.Find("AimNose")?.gameObject;
            _finLeftGo = _visualRoot.Find("FinLeft")?.gameObject;
            _finRightGo = _visualRoot.Find("FinRight")?.gameObject;
            _ringSpinner = _visualRoot.Find("RingSpinner");
            _ringGo = _ringSpinner != null ? _ringSpinner.gameObject : null;
        }
        Side.OnChange += OnSideChanged;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (!All.Contains(this)) All.Add(this);

        // If a real human joins and both hunter slots are occupied (one by a bot), free the bot slot for the human.
        if (!IsBot.Value && AssignAvailableSide() == 2)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var other = All[i];
                if (other != null && other != this && other.IsServerInitialized && other.IsBot.Value)
                {
                    other.Despawn();
                    break;
                }
            }
        }

        int assigned = AssignAvailableSide();
        Side.Value = assigned;
        ServerRespawn(forceSend: false, sendRevealRpc: false);

        if (IsBot.Value)
        {
            _botNextSonarTime = Time.unscaledTime + Random.Range(1.2f, 2.2f);
            _botWaypoint = PickBotPatrolPoint();
            _botNextWaypointTime = Time.unscaledTime + 3.5f;
        }

        if (TimeManager != null) TimeManager.OnTick += OnServerTick;
        string tag = IsBot.Value ? $"{EchoMode.SideName(assigned)} [BOT]" : $"{EchoMode.SideName(assigned)} (conn {OwnerId})";
        EchoGameState.Announce($"{tag} entered the arena");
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

        _lastFramePos = transform.position;
        ApplyInterpolationSetting();
        ApplySideVisual(Side.Value, false);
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
        return 2;
    }

    public void ServerRespawn(bool forceSend = true, bool sendRevealRpc = true)
    {
        if (!IsServerInitialized) return;
        _serverMove = Vector2.zero;
        _serverAim = Side.Value == 0 ? Vector2.right : Vector2.left;
        transform.position = EchoMode.SpawnForSide(Side.Value);
        UpdateVisualOrientation(_serverAim, true);
        if (forceSend && _nt != null && _nt.IsServerInitialized) _nt.ForceSend();
        if (sendRevealRpc && Side.Value < 2)
            RpcRevealEcho(1.6f, transform.position, Side.Value, false);
    }

    private void OnSideChanged(int prev, int next, bool asServer)
    {
        ApplySideVisual(next, false);
    }

    private void ApplySideVisual(int side, bool pingedBoost)
    {
        Color c = EchoMode.ColorForSide(side);
        float pulse = pingedBoost ? (2.8f + 1.2f * Mathf.Abs(Mathf.Sin(Time.time * 14f))) : 2.1f;

        if (_chassisGo != null)
            EchoArena.PaintLit(_chassisGo, new Color(0.08f, 0.11f, 0.16f), 0.72f, 0.78f);
        if (_finLeftGo != null)
            EchoArena.PaintLit(_finLeftGo, Color.Lerp(new Color(0.08f, 0.11f, 0.16f), c, 0.35f), 0.65f, 0.75f);
        if (_finRightGo != null)
            EchoArena.PaintLit(_finRightGo, Color.Lerp(new Color(0.08f, 0.11f, 0.16f), c, 0.35f), 0.65f, 0.75f);
        if (_coreGo != null)
            EchoArena.PaintHdr(_coreGo, Color.Lerp(c, Color.white, pingedBoost ? 0.45f : 0.22f), pulse);
        if (_aimNoseGo != null)
            EchoArena.PaintHdr(_aimNoseGo, Color.Lerp(c, Color.white, 0.4f), pulse * 1.15f);
        if (_ringGo != null)
            EchoArena.PaintHdr(_ringGo, c, pingedBoost ? 3.2f : 1.75f);

        if (_hunterLight != null)
        {
            _hunterLight.color = c;
            _hunterLight.range = pingedBoost ? 6.5f : 4.8f;
            _hunterLight.intensity = pingedBoost ? 3.8f : 2.2f;
        }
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
        UpdateStealthAndAnimation();

        if (!IsOwner || !IsClientInitialized) return;
        if (Side.Value >= 2) return;

        ReadLocalInput();
        if (MitigationEnabled)
            UpdateVisualOrientation(_localAim, false);
    }

    private void UpdateStealthAndAnimation()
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

        if (_hunterLight != null)
            _hunterLight.enabled = visible;

        if (visible && Side.Value >= 0 && Side.Value < 2)
        {
            ApplySideVisual(Side.Value, Time.time < _revealedUntil);
            if (_visualRoot != null)
            {
                _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 2.2f);
                float bob = Mathf.Sin(Time.time * 4.2f + Side.Value * 1.7f) * 0.06f;
                Vector3 back = -_visualRoot.forward * _recoil;
                _visualRoot.localPosition = new Vector3(back.x, bob, back.z);
            }
            if (_ringSpinner != null)
                _ringSpinner.Rotate(0f, 130f * Time.deltaTime, 0f, Space.Self);

            // For non-owner moving drones, orient smoothly along velocity delta
            if (!IsOwner)
            {
                Vector3 delta = transform.position - _lastFramePos;
                if (delta.sqrMagnitude > 0.0001f)
                    UpdateVisualOrientation(new Vector2(delta.x, delta.z).normalized, false);
            }
        }
        _lastFramePos = transform.position;
    }

    private void UpdateVisualOrientation(Vector2 aim, bool instant)
    {
        if (_visualRoot == null || aim.sqrMagnitude < 0.001f) return;
        Vector3 dir = new Vector3(aim.x, 0f, aim.y).normalized;
        Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
        _visualRoot.localRotation = instant
            ? targetRot
            : Quaternion.Slerp(_visualRoot.localRotation, targetRot, Mathf.Clamp01(Time.deltaTime * 18f));
    }

    private void ReadLocalInput()
    {
        if (Time.unscaledTime < _overrideMoveUntil)
        {
            _localMove = _overrideMove;
            return;
        }

        var kb = Keyboard.current;
        if (kb == null || EchoHud.EditingInput || EchoHud.BlocksGameplayInput)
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
                _recoil = 0.22f;
                _lastFireClientTime = Time.unscaledTime;
                ServerRequestFire(_localAim);
                break;

            case "C":
                for (int i = 0; i < 12; i++) ServerRequestFire(_localAim);
                ServerRequestSonar();
                EchoHud.Flash("CHEAT [C]: 12x FIRE SPAM SENT");
                break;

            case "X":
                ServerSetInput(new Vector2(50f, 0f), _localAim);
                EchoHud.Flash("CHEAT [X]: 50x SPEED INPUT SENT");
                break;

            case "T":
                transform.position = new Vector3(0f, EchoMode.PlayerY, 0f);
                if (IsServerInitialized)
                {
                    if (_nt != null && _nt.IsServerInitialized) _nt.ForceSend();
                    EchoGameState.Announce($"HOST CHEAT [T]: {EchoMode.SideName(Side.Value)} teleported to center!");
                    EchoHud.Flash("HOST TELEPORT SUCCEEDED (HOST = SERVER!)");
                    EchoCameraRig.Kick(0.25f, 0.22f);
                }
                else
                {
                    ServerReportTamper("TELEPORT");
                    EchoHud.Flash("CHEAT [T] REFUSED — SERVER SNAPS POSITION BACK");
                }
                break;

            case "G":
                if (EchoGameState.Instance != null)
                {
                    if (IsServerInitialized)
                    {
                        EchoGameState.Instance.Score0.Value = 9;
                        EchoGameState.Announce("HOST CHEAT [G]: Host rewrote Score0 = 9 directly!");
                        EchoHud.Flash("HOST SCORE HACK SUCCEEDED (9 : 0)!");
                        EchoCameraRig.Kick(0.25f, 0.25f);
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
        if (IsBot.Value)
            StepBotAi(dt);

        if (_serverMove.sqrMagnitude > 0.0001f)
        {
            Vector3 next = transform.position + new Vector3(_serverMove.x, 0f, _serverMove.y) * (MoveSpeed * dt);
            next = EchoArena.ResolveCircleWallsAndPillars(next, EchoMode.PlayerRadius);
            next.y = EchoMode.PlayerY;
            transform.position = next;
        }
        UpdateVisualOrientation(_serverAim, false);
        if (_nt != null && _nt.IsServerInitialized) _nt.ForceSend();
    }

    private void StepBotAi(float dt)
    {
        float now = Time.unscaledTime;

        // Find live human opponent
        EchoPlayer target = null;
        for (int i = 0; i < All.Count; i++)
        {
            var p = All[i];
            if (p != null && p != this && p.Side.Value >= 0 && p.Side.Value < 2)
            {
                target = p;
                break;
            }
        }

        if (target == null)
        {
            _serverMove = Vector2.zero;
            return;
        }

        // Fair stealth memory: bot only updates target position when target is actually revealed!
        if (target.IsRevealedNow)
        {
            _botLastKnownPos = target.transform.position;
            _botMemoryUntil = now + 3.0f;
        }

        bool hasMemory = now < _botMemoryUntil;

        // Periodic tactical sonar pulse when hunting or losing sight
        if (now >= _botNextSonarTime && now - _lastSonarServerTime >= SonarCooldown + 0.1f)
        {
            _botNextSonarTime = now + Random.Range(2.4f, 3.6f);
            ServerExecuteSonar();
        }

        if (now >= _botNextStrafeFlip)
        {
            _botNextStrafeFlip = now + Random.Range(1.2f, 2.4f);
            _botStrafeDir = -_botStrafeDir;
        }

        Vector3 myPos = transform.position;
        Vector3 desiredDir;

        if (hasMemory)
        {
            Vector3 toTarget = _botLastKnownPos - myPos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            Vector3 fwd = dist > 0.05f ? toTarget / dist : Vector3.left;
            Vector3 perp = new Vector3(-fwd.z, 0f, fwd.x) * _botStrafeDir;

            if (dist > 7.5f) desiredDir = (fwd + perp * 0.45f).normalized;
            else if (dist < 3.5f) desiredDir = (-fwd * 0.7f + perp * 0.9f).normalized;
            else desiredDir = (perp * 0.85f + fwd * 0.25f).normalized;

            _serverAim = new Vector2(fwd.x, fwd.z);

            // Fire Pulse Shot if line of sight to remembered/revealed target is clear
            if (dist < 14.5f && now - _lastFireServerTime >= FireCooldown + Random.Range(0.18f, 0.42f) && HasClearLineOfSight(myPos, _botLastKnownPos))
            {
                float spreadRad = Random.Range(-5.5f, 5.5f) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(spreadRad);
                float sin = Mathf.Sin(spreadRad);
                Vector2 aim = new Vector2(_serverAim.x * cos - _serverAim.y * sin, _serverAim.x * sin + _serverAim.y * cos);
                ServerExecuteFire(aim);
            }
        }
        else
        {
            Vector3 toWp = _botWaypoint - myPos;
            toWp.y = 0f;
            if (toWp.magnitude < 1.1f || now >= _botNextWaypointTime)
            {
                _botWaypoint = PickBotPatrolPoint();
                _botNextWaypointTime = now + Random.Range(2.8f, 4.6f);
                toWp = _botWaypoint - myPos;
                toWp.y = 0f;
            }
            desiredDir = toWp.sqrMagnitude > 0.01f ? toWp.normalized : Vector3.zero;
            if (desiredDir.sqrMagnitude > 0.01f)
                _serverAim = new Vector2(desiredDir.x, desiredDir.z);
        }

        // Obstacle avoidance steer if moving straight into a cover pillar
        Vector3 probe = myPos + desiredDir * 1.15f;
        if (EchoArena.HitsWallOrPillar(probe, EchoMode.PlayerRadius * 1.05f))
        {
            Vector3 alt = new Vector3(-desiredDir.z, 0f, desiredDir.x) * _botStrafeDir;
            desiredDir = (desiredDir * 0.2f + alt).normalized;
        }

        _serverMove = new Vector2(desiredDir.x, desiredDir.z) * 0.88f;
    }

    private static Vector3 PickBotPatrolPoint()
    {
        for (int tries = 0; tries < 12; tries++)
        {
            Vector3 candidate = new Vector3(
                Random.Range(-EchoMode.ArenaHalfW + 1.6f, EchoMode.ArenaHalfW - 1.6f),
                EchoMode.PlayerY,
                Random.Range(-EchoMode.ArenaHalfH + 1.4f, EchoMode.ArenaHalfH - 1.4f)
            );
            if (!EchoArena.HitsWallOrPillar(candidate, EchoMode.PlayerRadius * 1.8f))
                return candidate;
        }
        return new Vector3(0f, EchoMode.PlayerY, 0f);
    }

    private static bool HasClearLineOfSight(Vector3 from, Vector3 to)
    {
        const int samples = 10;
        for (int i = 1; i < samples; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)samples);
            if (EchoArena.HitsWallOrPillar(p, EchoMode.BoltRadius))
                return false;
        }
        return true;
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
        ServerExecuteSonar();
    }

    private void ServerExecuteSonar()
    {
        _lastSonarServerTime = Time.unscaledTime;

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
                other.RpcRevealEcho(RevealDuration, other.transform.position, Side.Value, true);
                if (IsBot.Value)
                {
                    _botLastKnownPos = other.transform.position;
                    _botMemoryUntil = Time.unscaledTime + 3.2f;
                }
            }
        }
        string label = IsBot.Value ? $"{EchoMode.SideName(Side.Value)} [BOT]" : EchoMode.SideName(Side.Value);
        EchoGameState.Announce($"{label} sonar pinged ({detected} target{(detected == 1 ? "" : "s")} revealed)");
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
        ServerExecuteFire(aim);
    }

    private void ServerExecuteFire(Vector2 aim)
    {
        _lastFireServerTime = Time.unscaledTime;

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

        RpcRevealEcho(SelfRevealFire, transform.position, Side.Value, false);
    }

    [ServerRpc]
    private void ServerReportTamper(string kind)
    {
        RejectCheat($"{kind} REFUSED BY SERVER");
        if (_nt != null && _nt.IsServerInitialized) _nt.ForceSend();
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
        EchoAudio.PlayCheatRefused();
        EchoCameraRig.Kick(0.14f, 0.18f);
    }

    [ObserversRpc]
    private void RpcSonarPulse(Vector3 origin, int senderSide)
    {
        _revealedUntil = Mathf.Max(_revealedUntil, Time.time + SelfRevealSonar);
        EchoSonarRing.Spawn(origin, EchoMode.ColorForSide(senderSide), 0.35f, SonarRange, 0.85f, true);
        EchoAudio.PlaySonarPing();
        EchoCameraRig.Kick(0.18f, 0.12f);
    }

    [ObserversRpc]
    private void RpcRevealEcho(float duration, Vector3 pos, int bySide, bool spawnBeacon)
    {
        _revealedUntil = Mathf.Max(_revealedUntil, Time.time + duration);
        Color targetCol = EchoMode.ColorForSide(Side.Value);
        EchoSonarRing.Spawn(pos, targetCol, 0.25f, 2.0f, 0.5f, false);
        if (spawnBeacon)
        {
            EchoVfx.SpawnEchoLockBeacon(pos, targetCol, Mathf.Min(1.7f, duration));
            if (!IsOwner) EchoAudio.PlayEchoLock();
        }
    }
}
