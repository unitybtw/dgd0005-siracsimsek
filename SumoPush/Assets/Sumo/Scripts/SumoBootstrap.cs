using System;
using System.Collections;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting.Tugboat;
using UnityEngine;

/// <summary>
/// Command-line startup so a headless server or an automated test client can run without UI.
/// A dedicated server build also starts automatically through UNITY_SERVER, but the command
/// line port must be applied before FishNet starts that server, so this component runs after
/// the NetworkManager has created its managers and before any Start() can auto-start a server.
/// </summary>
[DefaultExecutionOrder(100)]
public class SumoBootstrap : MonoBehaviour
{
    private NetworkManager _manager;

    private void Awake()
    {
        _manager = GetComponent<NetworkManager>();
        if (_manager == null) _manager = InstanceFinder.NetworkManager;
        if (_manager == null) return;

        string[] args = Environment.GetCommandLineArgs();

        // Read -port before FishNet's own Start() runs. A UNITY_SERVER build would otherwise
        // start on the default port 7770 and ignore -port.
        int portIndex = Array.IndexOf(args, "-port");
        if (portIndex >= 0 && portIndex + 1 < args.Length && ushort.TryParse(args[portIndex + 1], out ushort port))
        {
            if (_manager.TransportManager.Transport is Tugboat tugboat) tugboat.SetPort(port);
        }

        // FishNet's NetworkManager.Start() calls StartForHeadless(), which would start a
        // dedicated build on the default port. Disable that and start explicitly in Start().
        _manager.ServerManager.SetStartOnHeadless(false);
    }

    private IEnumerator Start()
    {
        NetworkManager manager = _manager;
        if (manager == null) yield break;

        // Let the NetworkManager finish its own Start(), then start the requested role.
        yield return null;

        string[] args = Environment.GetCommandLineArgs();

        int addressIndex = Array.IndexOf(args, "-address");
        if (addressIndex >= 0 && addressIndex + 1 < args.Length)
            manager.TransportManager.Transport.SetClientAddress(args[addressIndex + 1].Trim());

        bool server = Array.IndexOf(args, "-server") >= 0;
#if UNITY_SERVER
        server = true;
#endif
        if (server && !manager.IsServerStarted) manager.ServerManager.StartConnection();
        if (Array.IndexOf(args, "-client") >= 0 && !manager.IsClientStarted) manager.ClientManager.StartConnection();

        if (Array.IndexOf(args, "-host") >= 0)
        {
            manager.TransportManager.Transport.SetClientAddress("127.0.0.1");
            if (!manager.IsServerStarted) manager.ServerManager.StartConnection();
            if (!manager.IsClientStarted) manager.ClientManager.StartConnection();
        }

        int quitIndex = Array.IndexOf(args, "-quitAfter");
        if (quitIndex >= 0 && quitIndex + 1 < args.Length && float.TryParse(args[quitIndex + 1], out float seconds))
            StartCoroutine(QuitAfter(seconds));

        int latencyIndex = Array.IndexOf(args, "-latency");
        if (latencyIndex >= 0 && latencyIndex + 1 < args.Length && long.TryParse(args[latencyIndex + 1], out long latency))
        {
            manager.TransportManager.LatencySimulator.SetLatency(latency);
            manager.TransportManager.LatencySimulator.SetEnabled(true);
            Debug.Log($"[Sumo] Latency simulation ON: {latency} ms added on this side (enable it on one side only).");
        }
    }

    private static System.Collections.IEnumerator QuitAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        Debug.Log("[Sumo] -quitAfter reached, stopping.");
        Application.Quit();
    }
}
