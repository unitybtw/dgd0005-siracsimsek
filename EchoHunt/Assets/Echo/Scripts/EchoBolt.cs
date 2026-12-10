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

    private void Awake()
    {
        ShooterSide.OnChange += OnShooterSideChanged;
        _trail = GetComponent<TrailRenderer>();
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
    }

    private void OnShooterSideChanged(int prev, int next, bool asServer)
    {
        ApplyVisual(next);
    }

    private void ApplyVisual(int side)
    {
        Color c = EchoMode.ColorForSide(side);
        Color bright = Color.Lerp(c, Color.white, 0.35f);
        EchoArena.Paint(gameObject, bright);
        if (_trail != null)
        {
            _trail.sharedMaterial = EchoArena.SharedUnlitMaterial();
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
                if (p.OwnerId == _shooterOwnerId || p.Side.Value == ShooterSide.Value) continue;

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
        EchoSonarRing.Spawn(pos, EchoMode.ColorForSide(side), 0.12f, 1.3f, 0.25f, false);
    }
}
