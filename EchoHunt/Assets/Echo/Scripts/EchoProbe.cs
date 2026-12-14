using System;
using System.IO;
using System.Text;
using FishNet.Managing;
using UnityEngine;

public class EchoProbe : MonoBehaviour
{
    private string _probePath;
    private string _cmdPath;
    private int _lastSeq = -1;
    private float _nextWrite;
    private NetworkManager _manager;
    private EchoHud _hud;

    [Serializable]
    private class ProbeCmd
    {
        public int seq;
        public string action;
        public string arg;
        public float moveX;
        public float moveZ;
        public float aimX;
        public float aimZ;
        public float duration;
    }

    private void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        _probePath = GetArg(args, "-echoProbe", null);
        _cmdPath = GetArg(args, "-echoCmd", null);
        if (string.IsNullOrEmpty(_probePath) && string.IsNullOrEmpty(_cmdPath))
        {
            enabled = false;
            return;
        }
        _manager = FindFirstObjectByType<NetworkManager>();
        _hud = FindFirstObjectByType<EchoHud>();
    }

    private void Update()
    {
        PollCommands();
        if (!string.IsNullOrEmpty(_probePath) && Time.unscaledTime >= _nextWrite)
        {
            _nextWrite = Time.unscaledTime + 0.2f;
            WriteState();
        }
    }

    private void PollCommands()
    {
        if (string.IsNullOrEmpty(_cmdPath) || !File.Exists(_cmdPath)) return;
        try
        {
            string raw = File.ReadAllText(_cmdPath);
            var cmd = JsonUtility.FromJson<ProbeCmd>(raw);
            if (cmd == null || cmd.seq <= _lastSeq) return;
            _lastSeq = cmd.seq;

            switch (cmd.action)
            {
                case "move":
                    if (EchoPlayer.Local != null)
                        EchoPlayer.Local.SetScriptedInput(new Vector2(cmd.moveX, cmd.moveZ), new Vector2(cmd.aimX, cmd.aimZ), cmd.duration > 0f ? cmd.duration : 0.6f);
                    break;
                case "key":
                    if (EchoPlayer.Local != null)
                        EchoPlayer.Local.TriggerAction(cmd.arg);
                    break;
                case "relayHost":
                    if (_hud != null) _hud.StartRelayHost();
                    break;
                case "relayJoin":
                    if (_hud != null) _hud.JoinRelay(cmd.arg);
                    break;
                case "latency150":
                    if (_hud != null) _hud.SetSimulatedLatency(160);
                    break;
                case "latency0":
                    if (_hud != null) _hud.SetSimulatedLatency(0);
                    break;
                case "mitigationOff":
                    EchoPlayer.SetMitigationAll(false);
                    break;
                case "mitigationOn":
                    EchoPlayer.SetMitigationAll(true);
                    break;
                case "stopHost":
                    if (_hud != null) _hud.StopAllConnections();
                    break;
                case "toggleEsc":
                    if (_hud != null) _hud.TogglePauseMenu();
                    break;
                case "soloBot":
                    if (_hud != null) _hud.StartSoloVsBot();
                    break;
                case "capture":
                    if (!string.IsNullOrEmpty(cmd.arg))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(cmd.arg) ?? ".");
                        ScreenCapture.CaptureScreenshot(cmd.arg);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[EchoProbe] Command error: {ex.Message}");
        }
    }

    private void WriteState()
    {
        try
        {
            if (_manager == null) _manager = FindFirstObjectByType<NetworkManager>();
            var gs = EchoGameState.Instance;
            var lp = EchoPlayer.Local;
            bool isServer = _manager != null && _manager.IsServerStarted;
            bool isClient = _manager != null && _manager.IsClientStarted;
            long rtt = (isClient && !isServer && _manager.TimeManager != null) ? _manager.TimeManager.RoundTripTime : 0;
            var sim = _manager != null ? _manager.TransportManager.LatencySimulator : null;

            var sb = new StringBuilder();
            sb.Append("{");
            sb.Append($"\"dedicatedOnly\":{(EchoMode.DedicatedOnly ? "true" : "false")},");
            sb.Append($"\"isServer\":{(isServer ? "true" : "false")},");
            sb.Append($"\"isClient\":{(isClient ? "true" : "false")},");
            sb.Append($"\"isHost\":{(isServer && isClient ? "true" : "false")},");
            sb.Append($"\"rttMs\":{rtt},");
            sb.Append($"\"simLatencyMs\":{(sim != null && sim.GetEnabled() ? sim.GetLatency() : 0)},");
            sb.Append($"\"mitigation\":{(EchoPlayer.MitigationEnabled ? "true" : "false")},");
            sb.Append($"\"playerCount\":{EchoPlayer.All.Count},");
            sb.Append($"\"score0\":{(gs != null ? gs.Score0.Value : 0)},");
            sb.Append($"\"score1\":{(gs != null ? gs.Score1.Value : 0)},");
            sb.Append($"\"round\":{(gs != null ? gs.RoundNumber.Value : 0)},");
            sb.Append($"\"winner\":{(gs != null ? gs.WinnerSide.Value : -1)},");
            sb.Append($"\"localSide\":{(lp != null ? lp.Side.Value : -1)},");
            sb.Append($"\"localX\":{(lp != null ? lp.transform.position.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "0")},");
            sb.Append($"\"localZ\":{(lp != null ? lp.transform.position.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "0")},");
            sb.Append($"\"rejectedCheats\":{(lp != null ? lp.RejectedCheats.Value : 0)},");
            sb.Append($"\"hostLeft\":{(EchoHud.HostLeftBanner ? "true" : "false")},");
            sb.Append($"\"relayCode\":\"{Escape(EchoHud.ActiveRelayCode)}\",");
            sb.Append($"\"lastFlash\":\"{Escape(EchoHud.LastFlash)}\",");
            sb.Append("\"players\":[");
            for (int i = 0; i < EchoPlayer.All.Count; i++)
            {
                var p = EchoPlayer.All[i];
                if (i > 0) sb.Append(",");
                sb.Append($"{{\"side\":{p.Side.Value},\"x\":{p.transform.position.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)},\"z\":{p.transform.position.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)},\"revealed\":{(p.IsRevealedNow ? "true" : "false")},\"rejected\":{p.RejectedCheats.Value}}}");
            }
            sb.Append("]}");
            File.WriteAllText(_probePath, sb.ToString());
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[EchoProbe] Write error: {ex.Message}");
        }
    }

    private static string Escape(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");

    private static string GetArg(string[] args, string flag, string fallback)
    {
        int i = Array.IndexOf(args, flag);
        return (i >= 0 && i + 1 < args.Length) ? args[i + 1] : fallback;
    }
}
