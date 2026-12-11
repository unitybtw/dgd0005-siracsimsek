using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class EchoBolt : NetworkBehaviour
{
    public readonly SyncVar<int> ShooterSide = new SyncVar<int>(-1);

    private Vector3 _dir = Vector3.right;
    private int _shooterOwnerId = -1;
    private float _life = 1.6f;
    private const float Speed = 20f;

    private TrailRenderer _trail;
    private Light _boltLight;
    private Transform _core;

    private void Awake()
    {
        ShooterSide.OnChange += OnShooterSideChanged;
        _trail = GetComponent<TrailRenderer>();
        _boltLight = GetComponentInChildren<Light>(true);
        _core = transform.Find("BoltCore");
    }

    private void OnDestroy()
    {
        ShooterSide.OnChange -= OnShooterSideChanged;
    }

    public void ServerInit(int shooterSide, int shooterOwnerId, Vector3 dir)
    {
        if (!IsServerInitialized) return;
        ShooterSide.Value = shooterSide;
        _shooterOwnerId = shooterOwnerId;
        dir.y = 0f;
        _dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.right;
        _life = 1.6f;
        ApplyVisual(shooterSide);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        ApplyVisual(ShooterSide.Value);
        EchoAudio.PlayPulseFire();
        EchoCameraRig.Kick(0.14f, 0.08f);
    }

    private void OnShooterSideChanged(int prev, int next, bool asServer)
    {
        ApplyVisual(next);
    }

    private void ApplyVisual(int side)
    {
        Color c = EchoMode.ColorForSide(side);
        EchoArena.PaintHdr(gameObject, c, 2.8f);
        if (_core != null)
            EchoArena.PaintHdr(_core.gameObject, Color.white, 3.8f);

        if (_boltLight != null)
        {
            _boltLight.color = c;
            _boltLight.intensity = 4.2f;
            _boltLight.range = 5.0f;
        }

        if (_trail != null)
        {
            _trail.sharedMaterial = EchoArena.SharedParticleMaterial();
            Color bright = new Color(c.r * 2.8f, c.g * 2.8f, c.b * 2.8f, 1f);
            _trail.startColor = bright;
            _trail.endColor = new Color(c.r, c.g, c.b, 0f);
        }
    }

    private void FixedUpdate()
    {
        if (!IsServerInitialized) return;

        const int substeps = 4;
        float stepDt = Time.fixedDeltaTime / substeps;
        Vector3 pos = transform.position;
        float hitDistSq = (EchoMode.PlayerRadius + EchoMode.BoltRadius) * (EchoMode.PlayerRadius + EchoMode.BoltRadius);

        for (int s = 0; s < substeps; s++)
        {
            pos += _dir * (Speed * stepDt);
            pos.y = EchoMode.BoltY;

            if (EchoArena.HitsWallOrPillar(pos, EchoMode.BoltRadius))
            {
                transform.position = pos;
                RpcImpact(pos, ShooterSide.Value);
                Despawn();
                return;
            }

            for (int i = 0; i < EchoPlayer.All.Count; i++)
            {
                EchoPlayer p = EchoPlayer.All[i];
                if (p == null || !p.IsServerInitialized) continue;
                if (p.Side.Value < 0 || p.Side.Value >= 2) continue;
                if (p.Side.Value == ShooterSide.Value) continue;
                if (p.IsInvulnerable) continue;

                float dx = pos.x - p.transform.position.x;
                float dz = pos.z - p.transform.position.z;
                if (dx * dx + dz * dz <= hitDistSq)
                {
                    transform.position = pos;
                    if (EchoGameState.Instance != null)
                        EchoGameState.Instance.RegisterHit(ShooterSide.Value, p.Side.Value, pos);
                    p.ServerRespawn();
                    Despawn();
                    return;
                }
            }
        }

        transform.position = pos;
        _life -= Time.fixedDeltaTime;
        if (_life <= 0f)
            Despawn();
    }

    [ObserversRpc]
    private void RpcImpact(Vector3 pos, int side)
    {
        Color c = EchoMode.ColorForSide(side);
        EchoSonarRing.Spawn(pos, c, 0.12f, 1.5f, 0.28f, false);
        EchoVfx.SpawnSparkBurst(pos, c, 14, 6.8f, 0.11f);
        EchoAudio.PlayWallSpark();
        EchoCameraRig.Kick(0.12f, 0.06f);
    }
}
