using System;
using System.Collections;
using System.Text;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class EchoGameState : NetworkBehaviour
{
    public static EchoGameState Instance { get; private set; }
    public readonly SyncVar<int> Score0 = new SyncVar<int>(0);
    public readonly SyncVar<int> Score1 = new SyncVar<int>(0);
    public readonly SyncVar<int> RoundNumber = new SyncVar<int>(1);
    public readonly SyncVar<int> WinnerSide = new SyncVar<int>(-1);
    public readonly SyncList<string> Feed = new SyncList<string>();

    private Func<string> _panel;
    private Coroutine _resetRoutine;

    private void Awake() => Instance = this;

    private void Start()
    {
        _panel = Status;
        EchoHud.Panels.Add(_panel);
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        if (_resetRoutine != null) { StopCoroutine(_resetRoutine); _resetRoutine = null; }
        Score0.Value = 0;
        Score1.Value = 0;
        RoundNumber.Value = 1;
        WinnerSide.Value = -1;
        Feed.Clear();
        Announce("Echo Arena online; waiting for hunters");
    }

    public override void OnStopServer()
    {
        if (_resetRoutine != null) { StopCoroutine(_resetRoutine); _resetRoutine = null; }
        base.OnStopServer();
    }

    private void OnDestroy()
    {
        if (_panel != null) EchoHud.Panels.Remove(_panel);
        if (Instance == this) Instance = null;
    }

    public void RegisterHit(int shooterSide, int victimSide, Vector3 hitPos)
    {
        if (!IsServerInitialized || WinnerSide.Value >= 0) return;
        if (shooterSide < 0 || shooterSide > 1 || victimSide < 0 || victimSide > 1) return;

        if (shooterSide == 0) Score0.Value++;
        else Score1.Value++;

        string hitMsg = $"{EchoMode.SideName(shooterSide)} tagged {EchoMode.SideName(victimSide)}! ({Score0.Value} : {Score1.Value})";
        Announce(hitMsg);

        if (Score0.Value >= EchoMode.HitsToWin || Score1.Value >= EchoMode.HitsToWin)
        {
            WinnerSide.Value = shooterSide;
            // Clear any in-flight bolts so no phantom hits happen after round victory
            foreach (var bolt in FindObjectsByType<EchoBolt>(FindObjectsSortMode.None))
            {
                if (bolt != null && bolt.IsServerInitialized)
                    bolt.Despawn();
            }
            string winMsg = $"{EchoMode.SideName(shooterSide)} WINS ROUND {RoundNumber.Value}!";
            Announce(winMsg);
            RpcMatchBanner(winMsg, hitPos, shooterSide, true);
            if (_resetRoutine != null) StopCoroutine(_resetRoutine);
            _resetRoutine = StartCoroutine(ResetAfterDelay());
        }
        else
        {
            RpcMatchBanner(hitMsg, hitPos, shooterSide, false);
        }
    }

    private IEnumerator ResetAfterDelay()
    {
        yield return new WaitForSeconds(3.0f);
        if (!IsServerInitialized) yield break;
        Score0.Value = 0;
        Score1.Value = 0;
        WinnerSide.Value = -1;
        RoundNumber.Value++;
        foreach (var p in EchoPlayer.All)
        {
            if (p != null && p.IsServerInitialized && p.Side.Value < 2)
                p.ServerRespawn();
        }
        Announce($"Round {RoundNumber.Value} started!");
        RpcMatchBanner($"ROUND {RoundNumber.Value} — HUNT!", Vector3.zero, -1, false);
    }

    [ObserversRpc]
    private void RpcMatchBanner(string message, Vector3 hitPos, int shooterSide, bool isRoundWin)
    {
        EchoHud.Flash(message);
        if (shooterSide >= 0)
        {
            Color c = EchoMode.ColorForSide(shooterSide);
            EchoSonarRing.Spawn(hitPos, c, 0.35f, isRoundWin ? 8.5f : 5.2f, isRoundWin ? 0.9f : 0.6f, true);
            EchoVfx.SpawnSparkBurst(hitPos, c, isRoundWin ? 42 : 28, isRoundWin ? 11.5f : 9.2f, 0.16f);
            EchoCameraRig.Kick(isRoundWin ? 0.65f : 0.45f, isRoundWin ? 0.52f : 0.36f);
            if (isRoundWin) EchoAudio.PlayRoundWin();
            else EchoAudio.PlayHunterTagged();
        }
    }

    public static void Announce(string line)
    {
        if (Instance == null || !Instance.IsServerInitialized) return;
        Instance.Feed.Add(line);
        while (Instance.Feed.Count > 6) Instance.Feed.RemoveAt(0);
        Debug.Log($"[Server] {line}");
    }

    private string Status()
    {
        var obj = GetComponent<NetworkObject>();
        if (!obj.IsClientInitialized && !obj.IsServerInitialized) return "Connect to play Echo (Sonar Hunt).";
        var sb = new StringBuilder();
        foreach (string entry in Feed) sb.AppendLine("• " + entry);
        return sb.ToString();
    }
}
