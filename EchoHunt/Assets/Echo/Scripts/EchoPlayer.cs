using System.Collections.Generic;
using FishNet.Component.Transforming;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class EchoPlayer : NetworkBehaviour
{
    public static readonly List<EchoPlayer> All = new List<EchoPlayer>();
    public static EchoPlayer Local { get; private set; }
    public static bool MitigationEnabled = true;

    public NetworkObject BoltPrefab;

    public readonly SyncVar<int> Side = new SyncVar<int>(-1);
    public readonly SyncVar<int> RejectedCheats = new SyncVar<int>(0);
    public readonly SyncVar<bool> IsBot = new SyncVar<bool>(false);
    public readonly SyncVar<float> SyncAimAngle = new SyncVar<float>(0f);
    public readonly SyncVar<bool> SyncInvuln = new SyncVar<bool>(false);

    public const float MoveSpeed = 6.5f;
    public const float SonarRange = 9.0f;
    public const float SonarCooldown = 2.0f;
    public const float FireCooldown = 0.6f;
    public const float RevealDuration = 2.2f;
    public const float SelfRevealSonar = 1.05f;
    public const float SelfRevealFire = 0.80f;
    public const float SpawnInvulnDuration = 2.0f;
    public const float BotHearingRange = 10.5f;

    private NetworkTransform _nt;
    private Renderer[] _renderers;
    private Light _hunterLight;
    private LineRenderer _laserSight;
    private Transform _visualRoot;
    private GameObject _visualCyan;
    private GameObject _visualAmber;
    private Transform _cyanRingSpinner;
    private Transform _amberRingSpinner;
    private readonly List<GameObject> _armorDarkParts = new List<GameObject>();
    private readonly List<GameObject> _armorTrimParts = new List<GameObject>();
    private readonly List<GameObject> _glowCoreParts = new List<GameObject>();
    private readonly List<GameObject> _glowAccentParts = new List<GameObject>();
    private readonly List<GameObject> _ringParts = new List<GameObject>();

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
    private float _invulnUntil = 0f;
    private float _recoil = 0f;
    private bool _wasVisible;
    private float _decloakAnim = 1f;
    private bool _wasShielded;

    // Server-only fair Stealth Bot AI state (NEVER reads live cloaked position!)
    private Vector3 _botWaypoint;
    private Vector3 _botMemoryPos;
    private float _botMemoryUntil;
    private float _botReactionReadyTime;
    private float _botNextSonarTime;
    private float _botNextWaypointTime;
    private float _botNextAllowedFireTime;
    private float _botStrafeDir = 1f;
    private float _botNextStrafeFlip;

    public float SonarCooldownRemaining => Mathf.Max(0f, SonarCooldown - (Time.unscaledTime - _lastSonarClientTime));
    public float FireCooldownRemaining => Mathf.Max(0f, FireCooldown - (Time.unscaledTime - _lastFireClientTime));
    public bool IsRevealedNow => Time.time < _revealedUntil;
    public bool IsInvulnerable => Time.unscaledTime < _invulnUntil;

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

    // Notify any active AI bot WITHIN realistic hearing range of a single point-in-time sensory event.
    // The bot remembers ONLY that static snapshot — it NEVER tracks live movement through darkness!
    public static void NotifyBotsOfSensoryPing(Vector3 worldPos, int sourceSide, float memorySeconds, float inaccuracyRadius)
    {
        float now = Time.unscaledTime;
        for (int i = 0; i < All.Count; i++)
        {
            var bot = All[i];
            if (bot == null || !bot.IsServerInitialized || !bot.IsBot.Value) continue;
            if (bot.Side.Value == sourceSide || bot.Side.Value >= 2) continue;

            float dist = Vector2.Distance(new Vector2(worldPos.x, worldPos.z), new Vector2(bot.transform.position.x, bot.transform.position.z));
            if (dist > BotHearingRange) continue;

            Vector2 jitter = Random.insideUnitCircle * inaccuracyRadius;
            bot._botMemoryPos = new Vector3(worldPos.x + jitter.x, EchoMode.PlayerY, worldPos.z + jitter.y);
            bot._botMemoryUntil = now + memorySeconds;
            if (now >= bot._botReactionReadyTime)
                bot._botReactionReadyTime = now + Random.Range(0.40f, 0.60f);
        }
    }

    private void Awake()
    {
        _nt = GetComponent<NetworkTransform>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _hunterLight = GetComponentInChildren<Light>(true);
        _visualRoot = transform.Find("VisualRoot");
        if (_visualRoot != null)
        {
            _visualCyan = _visualRoot.Find("VisualCyan")?.gameObject;
            _visualAmber = _visualRoot.Find("VisualAmber")?.gameObject;
            CatalogModelParts(_visualCyan, ref _cyanRingSpinner);
            CatalogModelParts(_visualAmber, ref _amberRingSpinner);
        }
        Side.OnChange += OnSideChanged;
    }

    private void CatalogModelParts(GameObject modelRoot, ref Transform ringSpinner)
    {
        if (modelRoot == null) return;
        foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            if (n.Contains("RingSpinner"))
            {
                ringSpinner = r.transform;
                _ringParts.Add(r.gameObject);
            }
            else if (n.Contains("CoreOrb") || n.Contains("Visor") || n.Contains("MuzzleGlow"))
            {
                _glowCoreParts.Add(r.gameObject);
            }
            else if (n.Contains("Glow"))
            {
                _glowAccentParts.Add(r.gameObject);
            }
            else if (n.Contains("Spine") || n.Contains("Wing") || n.Contains("Fin") || n.Contains("Barrel") || n.Contains("Cannon"))
            {
                _armorTrimParts.Add(r.gameObject);
            }
            else
            {
                _armorDarkParts.Add(r.gameObject);
            }
        }
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (!All.Contains(this)) All.Add(this);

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
        ServerRespawn(forceSend: false, isInitialSpawn: true);

        if (IsBot.Value)
        {
            _botMemoryUntil = 0f;
            _botNextSonarTime = Time.unscaledTime + Random.Range(2.2f, 3.4f);
            _botNextAllowedFireTime = Time.unscaledTime + 2.0f;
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
        string tag = IsBot.Value ? $"{EchoMode.SideName(Side.Value)} [BOT]" : $"{EchoMode.SideName(Side.Value)} (conn {OwnerId})";
        EchoGameState.Announce($"{tag} left the arena");
        if (!IsClientInitialized) All.Remove(this);
        base.OnStopServer();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!All.Contains(this)) All.Add(this);
        if (IsOwner && !IsBot.Value)
        {
            Local = this;
            _localAim = Side.Value == 1 ? Vector2.left : Vector2.right;
            EnsureLaserSight();
        }

        ApplyInterpolationSetting();
        ApplySideVisual(Side.Value, false);
        // Brief initial spawn glint only (0.85s) so hunters quickly slip into darkness.
        _revealedUntil = Time.time + 0.85f;

        if (IsOwner && !IsBot.Value && TimeManager != null) TimeManager.OnTick += OnClientTick;
    }

    public override void OnStopClient()
    {
        if (TimeManager != null) TimeManager.OnTick -= OnClientTick;
        if (Local == this) Local = null;
        if (!IsServerInitialized) All.Remove(this);
        base.OnStopClient();
    }

    private void OnDestroy()
    {
        Side.OnChange -= OnSideChanged;
        if (Local == this) Local = null;
        All.Remove(this);
    }

    private void EnsureLaserSight()
    {
        if (_laserSight != null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isBatchMode)
            return;
        var go = new GameObject("LocalLaserSight");
        go.transform.SetParent(transform, false);
        _laserSight = go.AddComponent<LineRenderer>();
        _laserSight.useWorldSpace = true;
        _laserSight.positionCount = 2;
        _laserSight.startWidth = 0.045f;
        _laserSight.endWidth = 0.015f;
        _laserSight.sharedMaterial = EchoArena.SharedParticleMaterial();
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

    public void ServerRespawn(bool forceSend = true, bool isInitialSpawn = false)
    {
        if (!IsServerInitialized) return;
        _serverMove = Vector2.zero;

        Vector3 spawnPos = (isInitialSpawn || Side.Value >= 2)
            ? EchoMode.SpawnForSide(Side.Value)
            : PickSafeRespawnPoint();

        transform.position = spawnPos;
        if (isInitialSpawn || Side.Value >= 2)
        {
            _serverAim = Side.Value == 0 ? Vector2.right : Vector2.left;
        }
        else
        {
            Vector2 inward = new Vector2(-spawnPos.x, -spawnPos.z);
            _serverAim = inward.sqrMagnitude > 0.01f ? inward.normalized : (Side.Value == 0 ? Vector2.right : Vector2.left);
        }
        SyncAimAngle.Value = Mathf.Atan2(_serverAim.y, _serverAim.x);

        _invulnUntil = Time.unscaledTime + SpawnInvulnDuration;
        SyncInvuln.Value = true;
        _lastSonarServerTime = -10f;
        _lastFireServerTime = -10f;
        _lastSonarClientTime = -10f;
        _lastFireClientTime = -10f;
        _revealedUntil = 0f;

        // Clear bot memory on any respawn so bot never spawn-camps or remembers pre-death position!
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] != null && All[i].IsBot.Value)
                All[i]._botMemoryUntil = 0f;
        }
        if (IsBot.Value)
        {
            _botMemoryUntil = 0f;
            _botNextAllowedFireTime = Time.unscaledTime + 1.8f;
            _botWaypoint = PickBotPatrolPoint();
        }

        UpdateVisualOrientation(_serverAim, true);
        if (forceSend && _nt != null && _nt.IsServerInitialized) _nt.ForceSend();

        if (!isInitialSpawn && Side.Value < 2)
        {
            // Slip back into stealth immediately on all clients (NEVER reveal new respawn point to enemy!)
            RpcStealthRespawn();
            if (!IsBot.Value && Owner != null && Owner.IsValid)
                TargetSpawnReady(Owner, spawnPos);
        }
    }

    private Vector3 PickSafeRespawnPoint()
    {
        Vector3[] candidates = EchoMode.RespawnPoints;
        EchoBolt[] activeBolts = FindObjectsByType<EchoBolt>(FindObjectsSortMode.None);

        int bestIdx = 0;
        int secondIdx = 1;
        float bestScore = float.NegativeInfinity;
        float secondScore = float.NegativeInfinity;

        for (int i = 0; i < candidates.Length; i++)
        {
            Vector3 pt = candidates[i];
            if (EchoArena.HitsWallOrPillar(pt, EchoMode.PlayerRadius * 1.15f)) continue;

            float minEnemyDist = 25f;
            bool anyEnemyHasLos = false;
            for (int j = 0; j < All.Count; j++)
            {
                EchoPlayer other = All[j];
                if (other == null || other == this || !other.IsServerInitialized || other.Side.Value >= 2) continue;
                float d = Vector2.Distance(new Vector2(pt.x, pt.z), new Vector2(other.transform.position.x, other.transform.position.z));
                if (d < minEnemyDist) minEnemyDist = d;
                if (HasClearLineOfSight(other.transform.position, pt))
                    anyEnemyHasLos = true;
            }

            float boltPenalty = 0f;
            for (int b = 0; b < activeBolts.Length; b++)
            {
                if (activeBolts[b] == null) continue;
                float bd = Vector2.Distance(new Vector2(pt.x, pt.z), new Vector2(activeBolts[b].transform.position.x, activeBolts[b].transform.position.z));
                if (bd < 4.5f) boltPenalty += 10f;
            }

            // Strongly prefer farthest flank broken by cover pillars (out of enemy sightlines & away from bolts!)
            float score = minEnemyDist + (anyEnemyHasLos ? 0f : 5.5f) - boltPenalty + Random.Range(0f, 0.8f);
            if (score > bestScore)
            {
                secondScore = bestScore;
                secondIdx = bestIdx;
                bestScore = score;
                bestIdx = i;
            }
            else if (score > secondScore)
            {
                secondScore = score;
                secondIdx = i;
            }
        }

        // Randomize between top 2 safest flanks when both are comfortably far from opponent so respawn is unpredictable
        if (secondScore > bestScore - 2.2f && Random.value < 0.42f)
            return candidates[secondIdx];
        return candidates[bestIdx];
    }

    [ObserversRpc]
    private void RpcStealthRespawn()
    {
        // Victim re-enters darkness silently at their new safe flank (no enemy GPS reveal!)
        _revealedUntil = 0f;
    }

    [TargetRpc]
    private void TargetSpawnReady(NetworkConnection conn, Vector3 pos)
    {
        _lastSonarClientTime = -10f;
        _lastFireClientTime = -10f;
        _decloakAnim = 0f;
        EchoVfx.SpawnMaterializeEffect(pos, EchoMode.ColorForSide(Side.Value));
    }

    private void OnSideChanged(int prev, int next, bool asServer)
    {
        if (IsOwner && !IsBot.Value && (next == 0 || next == 1))
            _localAim = next == 1 ? Vector2.left : Vector2.right;
        ApplySideVisual(next, false);
    }

    private void ApplySideVisual(int side, bool pingedBoost)
    {
        if (_visualCyan != null) _visualCyan.SetActive(side == 0);
        if (_visualAmber != null) _visualAmber.SetActive(side == 1);

        Color c = EchoMode.ColorForSide(side);
        bool shielded = SyncInvuln.Value;
        float decloakFlash = Mathf.Clamp01(1f - _decloakAnim) * 1.45f;
        float pulse = shielded ? (2.15f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 18f)))
            : pingedBoost ? (1.95f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 14f)) + decloakFlash) : (1.55f + decloakFlash);

        Color hullCol = shielded ? new Color(0.32f, 0.40f, 0.54f) : Color.Lerp(new Color(0.14f, 0.19f, 0.28f), c, decloakFlash * 0.25f);
        Color trimCol = Color.Lerp(new Color(0.24f, 0.32f, 0.44f), c, shielded ? 0.30f : Mathf.Clamp01(0.34f + decloakFlash * 0.35f));
        Color coreCol = Color.Lerp(c, Color.white, shielded ? 0.58f : pingedBoost ? Mathf.Clamp01(0.32f + decloakFlash * 0.35f) : 0.18f);
        Color accentCol = Color.Lerp(c, Color.white, shielded ? 0.45f : 0.08f);
        Color ringCol = shielded ? Color.white : c;
        float ringIntensity = shielded ? 2.4f : pingedBoost ? 2.1f : 1.35f;

        for (int i = 0; i < _armorDarkParts.Count; i++)
            if (_armorDarkParts[i].activeInHierarchy) EchoArena.PaintLit(_armorDarkParts[i], hullCol, 0.72f, 0.78f);
        for (int i = 0; i < _armorTrimParts.Count; i++)
            if (_armorTrimParts[i].activeInHierarchy) EchoArena.PaintLit(_armorTrimParts[i], trimCol, 0.68f, 0.82f);
        for (int i = 0; i < _glowCoreParts.Count; i++)
            if (_glowCoreParts[i].activeInHierarchy) EchoArena.PaintHdr(_glowCoreParts[i], coreCol, pulse * 1.10f);
        for (int i = 0; i < _glowAccentParts.Count; i++)
            if (_glowAccentParts[i].activeInHierarchy) EchoArena.PaintHdr(_glowAccentParts[i], accentCol, pulse * 0.80f);
        for (int i = 0; i < _ringParts.Count; i++)
            if (_ringParts[i].activeInHierarchy) EchoArena.PaintHdr(_ringParts[i], ringCol, ringIntensity);

        if (_hunterLight != null)
        {
            _hunterLight.color = c;
            _hunterLight.range = pingedBoost ? 6.0f : 4.6f;
            _hunterLight.intensity = pingedBoost ? 3.0f : 2.0f;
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

        if (!IsOwner || IsBot.Value || !IsClientInitialized) return;
        if (Side.Value >= 2) return;

        ReadLocalInput();
        UpdateVisualOrientation(_localAim, false);
        UpdateLaserSight();
    }

    private void UpdateLaserSight()
    {
        if (_laserSight == null) return;
        bool roundOver = EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0;
        bool active = Side.Value >= 0 && Side.Value < 2 && !EchoHud.BlocksGameplayInput && !roundOver;
        _laserSight.enabled = active;
        if (!active) return;

        Vector3 dir = new Vector3(_localAim.x, 0f, _localAim.y).normalized;
        Vector3 start = new Vector3(transform.position.x, EchoMode.BoltY, transform.position.z) + dir * 0.64f;
        float maxLen = 3.2f;
        Vector3 end = start + dir * maxLen;

        // Match exact EchoBolt collision radius (EchoMode.BoltRadius) so laser sight never lies about pillar clearance!
        if (EchoArena.HitsWallOrPillar(start, EchoMode.BoltRadius))
        {
            end = start;
        }
        else
        {
            const int steps = 20;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 probe = start + dir * (maxLen * (i / (float)steps));
                if (EchoArena.HitsWallOrPillar(probe, EchoMode.BoltRadius))
                {
                    end = probe;
                    break;
                }
            }
        }

        Color c = EchoMode.ColorForSide(Side.Value);
        _laserSight.startColor = new Color(c.r * 1.6f, c.g * 1.6f, c.b * 1.6f, 0.55f);
        _laserSight.endColor = new Color(c.r, c.g, c.b, 0.04f);
        _laserSight.SetPosition(0, start);
        _laserSight.SetPosition(1, end);
    }

    private void UpdateStealthAndAnimation()
    {
        if (_renderers == null || _renderers.Length == 0) return;

        bool isLocalHuman = IsOwner && !IsBot.Value;
        bool visible;
        if (Side.Value < 0 || Side.Value >= 2)
        {
            visible = false;
        }
        else if (isLocalHuman)
        {
            visible = true;
        }
        else
        {
            bool localIsSpectator = Local != null && Local.Side.Value >= 2;
            bool roundEnded = EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0;
            visible = localIsSpectator || roundEnded || Time.time < _revealedUntil;
        }

        // Trigger crisp acoustic decloak materialization animation when an enemy hunter appears!
        if (visible && !_wasVisible && Side.Value >= 0 && Side.Value < 2)
        {
            _decloakAnim = 0f;
            if (!isLocalHuman)
                EchoVfx.SpawnDecloakBurst(transform.position, EchoMode.ColorForSide(Side.Value));
        }
        _wasVisible = visible;

        // Trigger dual ascending spawn materialization rings when spawn shield activates
        bool shieldedNow = SyncInvuln.Value;
        if (shieldedNow && !_wasShielded && visible && Side.Value >= 0 && Side.Value < 2)
        {
            _decloakAnim = 0f;
            EchoVfx.SpawnMaterializeEffect(transform.position, EchoMode.ColorForSide(Side.Value));
        }
        _wasShielded = shieldedNow;

        // Subtle acoustic phase-out flicker over final 0.30s before enemy slips back into darkness
        bool renderOn = visible;
        float phaseScale = 1f;
        if (visible && !isLocalHuman && Side.Value >= 0 && Side.Value < 2)
        {
            bool roundEnded = EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0;
            float rem = _revealedUntil - Time.time;
            if (!roundEnded && rem > 0f && rem < 0.30f)
            {
                float fadeU = rem / 0.30f;
                phaseScale = Mathf.Lerp(0.84f, 1f, fadeU);
                renderOn = Mathf.Sin(Time.time * 78f) > -0.25f;
            }
        }

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null && _renderers[i] != _laserSight)
                _renderers[i].enabled = renderOn;
        }

        if (_hunterLight != null)
            _hunterLight.enabled = renderOn;

        if (visible && Side.Value >= 0 && Side.Value < 2)
        {
            _decloakAnim = Mathf.MoveTowards(_decloakAnim, 1f, Time.deltaTime / 0.22f);
            ApplySideVisual(Side.Value, Time.time < _revealedUntil);
            if (_visualRoot != null)
            {
                // Elastic kinetic materialization pop (0.68 -> 1.06 -> 1.00) + smooth hover bob + recoil
                float pop = _decloakAnim < 1f
                    ? (1f - Mathf.Pow(1f - _decloakAnim, 3f) * Mathf.Cos(_decloakAnim * Mathf.PI * 1.35f) * 0.34f)
                    : 1f;
                float s = pop * phaseScale;
                _visualRoot.localScale = new Vector3(s, Mathf.Lerp(0.76f, 1f, _decloakAnim) * phaseScale, s);

                _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 2.4f);
                float bob = Mathf.Sin(Time.time * 4.2f + Side.Value * 1.7f) * 0.055f;
                Vector3 back = -_visualRoot.forward * _recoil;
                _visualRoot.localPosition = new Vector3(back.x, bob, back.z);
            }
            Transform activeRing = Side.Value == 0 ? _cyanRingSpinner : (Side.Value == 1 ? _amberRingSpinner : null);
            if (activeRing != null)
                activeRing.Rotate(0f, 130f * Time.deltaTime, 0f, Space.Self);

            // Sync remote player & bot facing direction cleanly from authoritative SyncAimAngle!
            if (!IsOwner || IsBot.Value)
            {
                float a = SyncAimAngle.Value;
                UpdateVisualOrientation(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), false);
            }
        }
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
                if (diff.sqrMagnitude > 0.09f) _localAim = diff.normalized;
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
        if (!IsOwner || IsBot.Value || !IsClientInitialized) return;
        switch (action)
        {
            case "Space":
                if (EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0) return;
                if (SonarCooldownRemaining > 0.04f) return;
                if (MitigationEnabled)
                    EchoSonarRing.Spawn(transform.position, EchoMode.ColorForSide(Side.Value) * 0.45f, 0.35f, 3.0f, 0.25f, false);
                _lastSonarClientTime = Time.unscaledTime;
                ServerRequestSonar();
                break;

            case "Fire":
            case "F":
                if (EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0) return;
                if (FireCooldownRemaining > 0.04f) return;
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
        if (!IsOwner || IsBot.Value || !IsClientInitialized || Side.Value >= 2) return;
        ServerSetInput(_localMove, _localAim);
    }

    private void OnServerTick()
    {
        if (!IsServerInitialized || Side.Value >= 2) return;
        bool invNow = Time.unscaledTime < _invulnUntil;
        if (SyncInvuln.Value != invNow) SyncInvuln.Value = invNow;

        if (EchoGameState.Instance != null && EchoGameState.Instance.WinnerSide.Value >= 0) return;

        float dt = (float)TimeManager.TickDelta;
        if (IsBot.Value)
            StepBotAi(dt);

        Vector3 next = transform.position;
        if (_serverMove.sqrMagnitude > 0.0001f)
            next += new Vector3(_serverMove.x, 0f, _serverMove.y) * (MoveSpeed * dt);

        // Hunter-vs-Hunter circle separation so players never clip through each other
        float minPlayerDist = EchoMode.PlayerRadius * 2.0f;
        for (int i = 0; i < All.Count; i++)
        {
            EchoPlayer other = All[i];
            if (other == null || other == this || !other.IsServerInitialized || other.Side.Value >= 2) continue;
            float dx = next.x - other.transform.position.x;
            float dz = next.z - other.transform.position.z;
            float dSq = dx * dx + dz * dz;
            if (dSq < minPlayerDist * minPlayerDist)
            {
                if (dSq > 0.0001f)
                {
                    float d = Mathf.Sqrt(dSq);
                    float push = (minPlayerDist - d) * 0.5f;
                    next.x += (dx / d) * push;
                    next.z += (dz / d) * push;
                }
                else
                {
                    next.x += (Side.Value == 0 ? -0.25f : 0.25f);
                }
            }
        }

        next = EchoArena.ResolveCircleWallsAndPillars(next, EchoMode.PlayerRadius);
        next.y = EchoMode.PlayerY;
        transform.position = next;

        if (_serverAim.sqrMagnitude > 0.001f)
            SyncAimAngle.Value = Mathf.Atan2(_serverAim.y, _serverAim.x);
        UpdateVisualOrientation(_serverAim, false);
        if (_nt != null && _nt.IsServerInitialized) _nt.ForceSend();
    }

    private void StepBotAi(float dt)
    {
        float now = Time.unscaledTime;

        // Check if an opponent exists (NEVER reads opponent's live cloaked transform!)
        bool opponentExists = false;
        for (int i = 0; i < All.Count; i++)
        {
            var p = All[i];
            if (p != null && p != this && p.Side.Value >= 0 && p.Side.Value < 2)
            {
                opponentExists = true;
                break;
            }
        }
        if (!opponentExists)
        {
            _serverMove = Vector2.zero;
            return;
        }

        bool hasMemory = now < _botMemoryUntil;

        // Pulse sonar periodically while hunting (3.2–4.8s interval so bot also exposes itself fairly)
        if (now >= _botNextSonarTime && now - _lastSonarServerTime >= SonarCooldown + 0.4f)
        {
            _botNextSonarTime = now + Random.Range(3.2f, 4.8f);
            ServerExecuteSonar();
        }

        if (now >= _botNextStrafeFlip)
        {
            _botNextStrafeFlip = now + Random.Range(1.4f, 2.6f);
            _botStrafeDir = -_botStrafeDir;
        }

        Vector3 myPos = transform.position;
        Vector3 desiredDir;

        if (hasMemory)
        {
            // Move & aim ONLY toward the remembered static snapshot (_botMemoryPos), never wallhack-tracking!
            Vector3 toMem = _botMemoryPos - myPos;
            toMem.y = 0f;
            float dist = toMem.magnitude;
            Vector3 fwd = dist > 0.1f ? toMem / dist : Vector3.left;
            Vector3 perp = new Vector3(-fwd.z, 0f, fwd.x) * _botStrafeDir;

            if (dist > 7.0f) desiredDir = (fwd + perp * 0.45f).normalized;
            else if (dist < 3.5f) desiredDir = (-fwd * 0.65f + perp * 0.9f).normalized;
            else desiredDir = (perp * 0.85f + fwd * 0.2f).normalized;

            _serverAim = new Vector2(fwd.x, fwd.z);

            // Fire only after human reaction delay, with fair cadence (1.0–1.5s) and ±9.5° human spread
            if (now >= _botReactionReadyTime && now >= _botNextAllowedFireTime
                && dist > 1.2f && dist < 13.0f
                && now - _lastFireServerTime >= FireCooldown + 0.1f
                && HasClearLineOfSight(myPos, _botMemoryPos))
            {
                _botNextAllowedFireTime = now + Random.Range(1.05f, 1.55f);
                float spreadRad = Random.Range(-9.5f, 9.5f) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(spreadRad);
                float sin = Mathf.Sin(spreadRad);
                Vector2 aim = new Vector2(_serverAim.x * cos - _serverAim.y * sin, _serverAim.x * sin + _serverAim.y * cos);
                ServerExecuteFire(aim);
            }
        }
        else
        {
            // Blind patrol around cover pillars when opponent is hidden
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

        // Smooth obstacle avoidance around cover pillars
        Vector3 probe = myPos + desiredDir * 1.2f;
        if (EchoArena.HitsWallOrPillar(probe, EchoMode.PlayerRadius * 1.1f))
        {
            Vector3 alt = new Vector3(-desiredDir.z, 0f, desiredDir.x) * _botStrafeDir;
            desiredDir = (desiredDir * 0.15f + alt).normalized;
        }

        _serverMove = new Vector2(desiredDir.x, desiredDir.z) * 0.80f;
    }

    private static Vector3 PickBotPatrolPoint()
    {
        for (int tries = 0; tries < 14; tries++)
        {
            Vector3 candidate = new Vector3(
                Random.Range(-EchoMode.ArenaHalfW + 1.8f, EchoMode.ArenaHalfW - 1.8f),
                EchoMode.PlayerY,
                Random.Range(-EchoMode.ArenaHalfH + 1.5f, EchoMode.ArenaHalfH - 1.5f)
            );
            if (!EchoArena.HitsWallOrPillar(candidate, EchoMode.PlayerRadius * 1.9f))
                return candidate;
        }
        return new Vector3(0f, EchoMode.PlayerY, 0f);
    }

    private static bool HasClearLineOfSight(Vector3 from, Vector3 to)
    {
        const int samples = 12;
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

        // If a human pulses sonar, nearby bots hear the origin snapshot (with slight inaccuracy), just like a human sees the ring!
        if (!IsBot.Value)
            NotifyBotsOfSensoryPing(origin, Side.Value, 1.5f, 0.9f);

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
                    // Bot records ONLY this single sonar-hit snapshot (never live tracking!)
                    _botMemoryPos = other.transform.position;
                    _botMemoryUntil = Time.unscaledTime + 1.85f;
                    _botReactionReadyTime = Time.unscaledTime + Random.Range(0.35f, 0.52f);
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
        // Firing immediately drops spawn protection (no invincible shooting!)
        _invulnUntil = 0f;
        SyncInvuln.Value = false;

        if (!float.IsFinite(aim.x) || !float.IsFinite(aim.y) || aim.sqrMagnitude < 0.001f)
            aim = _serverAim.sqrMagnitude > 0.001f ? _serverAim : Vector2.right;
        aim.Normalize();
        _serverAim = aim;
        SyncAimAngle.Value = Mathf.Atan2(aim.y, aim.x);

        if (BoltPrefab == null)
        {
            Debug.LogWarning("[EchoPlayer] BoltPrefab is not assigned.");
            return;
        }

        Vector3 dir = new Vector3(aim.x, 0f, aim.y);
        Vector3 spawnPos = transform.position + dir * 0.64f;
        spawnPos.y = EchoMode.BoltY;

        // Prevent shooting straight through a cover pillar when pressed against it!
        if (EchoArena.HitsWallOrPillar(spawnPos, EchoMode.BoltRadius))
        {
            RpcMuzzleBlocked(spawnPos, Side.Value);
            return;
        }

        NetworkObject nob = Instantiate(BoltPrefab, spawnPos, Quaternion.identity);
        ServerManager.Spawn(nob);
        var bolt = nob.GetComponent<EchoBolt>();
        if (bolt != null) bolt.ServerInit(Side.Value, OwnerId, dir);

        RpcRevealEcho(SelfRevealFire, transform.position, Side.Value, false);
        // Firing exposes your muzzle flash briefly to nearby bots too (static snapshot only!)
        if (!IsBot.Value)
            NotifyBotsOfSensoryPing(transform.position, Side.Value, 1.35f, 0.75f);
    }

    [ObserversRpc]
    private void RpcMuzzleBlocked(Vector3 pos, int side)
    {
        Color c = EchoMode.ColorForSide(side);
        EchoVfx.SpawnSparkBurst(pos, c, 8, 5.0f, 0.09f);
        EchoAudio.PlayWallSpark();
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
        // Only kick camera if this is our own sonar or we are close to the wave
        bool close = Local == null || Local == this || Vector3.Distance(Local.transform.position, origin) < 7.5f;
        if (close) EchoCameraRig.Kick(0.16f, 0.10f);
    }

    [ObserversRpc]
    private void RpcRevealEcho(float duration, Vector3 pos, int bySide, bool spawnBeacon)
    {
        _revealedUntil = Mathf.Max(_revealedUntil, Time.time + duration);
        Color targetCol = EchoMode.ColorForSide(Side.Value);
        EchoSonarRing.Spawn(pos, targetCol, 0.25f, 1.9f, 0.48f, false);
        if (spawnBeacon)
        {
            EchoVfx.SpawnEchoLockBeacon(pos, targetCol, Mathf.Min(1.6f, duration));
            if (!IsOwner || IsBot.Value) EchoAudio.PlayEchoLock();
        }
    }
}
