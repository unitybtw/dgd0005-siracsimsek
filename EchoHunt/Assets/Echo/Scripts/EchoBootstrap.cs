using System;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.UTP;
using UnityEngine;

public class EchoBootstrap : MonoBehaviour
{
    private NetworkManager _manager;

    private void Awake()
    {
        _manager = GetComponent<NetworkManager>();
        Application.runInBackground = true;
    }

    private void Start()
    {
        if (_manager == null) return;
        string[] args = Environment.GetCommandLineArgs();

        string address = GetArg(args, "-echoAddress", "127.0.0.1");
        ushort port = 7770;
        if (ushort.TryParse(GetArg(args, "-echoPort", "7770"), out ushort parsedPort))
            port = parsedPort;

        if (long.TryParse(GetArg(args, "-echoLatency", "0"), out long latencyMs) && latencyMs > 0)
        {
            _manager.TransportManager.LatencySimulator.SetLatency(latencyMs);
            _manager.TransportManager.LatencySimulator.SetEnabled(true);
            Debug.Log($"[EchoBootstrap] LatencySimulator enabled at {latencyMs} ms");
        }

        _manager.ServerManager.OnServerConnectionState += s =>
            Debug.Log($"[EchoNet] Server state: {s.ConnectionState}");
        _manager.ClientManager.OnClientConnectionState += s =>
            Debug.Log($"[EchoNet] Client state: {s.ConnectionState}");
        _manager.ServerManager.OnRemoteConnectionState += (conn, s) =>
            Debug.Log($"[EchoNet] Remote conn {conn.ClientId}: {s.ConnectionState}");

#if UNITY_SERVER
        bool autoServer = true;
#else
        bool autoServer = Array.IndexOf(args, "-echoServer") >= 0;
#endif
        bool autoHost = !EchoMode.DedicatedOnly && Array.IndexOf(args, "-echoHost") >= 0;
        bool autoClient = Array.IndexOf(args, "-echoClient") >= 0;

        if (autoServer)
        {
            Application.targetFrameRate = 60;
            ConfigureDirect(_manager, "127.0.0.1", port, "0.0.0.0");
            _manager.ServerManager.StartConnection();
            Debug.Log($"[EchoBootstrap] Dedicated Server started on port {port}");
        }
        else if (autoHost)
        {
            ConfigureDirect(_manager, "127.0.0.1", port, "0.0.0.0");
            _manager.ServerManager.StartConnection();
            _manager.ClientManager.StartConnection();
            Debug.Log($"[EchoBootstrap] Listen Host started on port {port}");
        }
        else if (autoClient)
        {
            ConfigureDirect(_manager, address, port, string.Empty);
            _manager.ClientManager.StartConnection();
            Debug.Log($"[EchoBootstrap] Client connecting to {address}:{port}");
        }
    }

    public static void ConfigureDirect(NetworkManager manager, string address, ushort port, string listenAddress)
    {
        var utp = manager.TransportManager.GetTransport<UnityTransport>();
        if (utp != null)
        {
            utp.SetConnectionData(address, port, listenAddress);
            return;
        }
        var t = manager.TransportManager.Transport;
        if (t != null)
        {
            t.SetClientAddress(address);
            t.SetPort(port);
        }
    }

    private static string GetArg(string[] args, string flag, string fallback)
    {
        int i = Array.IndexOf(args, flag);
        return (i >= 0 && i + 1 < args.Length) ? args[i + 1] : fallback;
    }
}
