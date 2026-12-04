using System;
using System.Collections.Generic;
using System.Reflection;
using Epic.OnlineServices.P2P;
using FishNet;
using FishNet.Editing.NetworkProfiler;
using FishNet.Managing;
using FishNet.Managing.Statistic;
using FishNet.Transporting;
using FishNet.Transporting.FishyEOSPlugin;
using UnityEngine;

public class ConnectionHud : MonoBehaviour
{
    public static readonly List<Func<string>> Panels = new List<Func<string>>();
    public static bool EditingAddress { get; private set; }
    private static readonly List<string> flashes = new List<string>();
    private static float flashUntil;
    private NetworkManager manager;
    private NetworkTrafficStatistics statistics;
    private string address = "127.0.0.1";
    private string _joinCode = "";
    private string _relayCode = "";
    private bool _relayBusy;
    private string _myId = "";
    private string _hostId = "";
    private bool _forceRelay;
    private bool _clientWasStarted;
    private ulong _peerNotifyHandle;
    private double serverIn, serverOut, clientIn, clientOut;
    public double ServerOutBytesPerSecond => serverOut;
    private double si, so, ci, co;
    private float sampleAt;
    private GUIStyle title, body;
    private Vector2 scroll;
    // FishNet 4.7.3 exposes the statistics event but keeps its traffic totals internal.
    private static readonly FieldInfo inbound = typeof(BidirectionalNetworkTraffic).GetField("InboundTraffic", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo outbound = typeof(BidirectionalNetworkTraffic).GetField("OutboundTraffic", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo bytes = inbound.FieldType.GetField("Bytes");
    private void Start()
    {
        manager = InstanceFinder.NetworkManager;
        sampleAt = Time.unscaledTime;
        if (manager != null)
            manager.ServerManager.OnServerConnectionState += OnServerState;
        if (manager != null)
            manager.ClientManager.OnClientConnectionState += OnClientState;
        if (manager != null && manager.StatisticsManager.TryGetNetworkTrafficStatistics(out statistics))
            statistics.OnNetworkTraffic += Traffic;
    }
    private static double Total(BidirectionalNetworkTraffic traffic, FieldInfo direction)
    {
        if (traffic == null) return 0;
        object data = direction.GetValue(traffic);
        return data == null ? 0 : Convert.ToDouble(bytes.GetValue(data));
    }
    private void Traffic(uint tick, BidirectionalNetworkTraffic server, BidirectionalNetworkTraffic client)
    {
        si += Total(server, inbound); so += Total(server, outbound);
        ci += Total(client, inbound); co += Total(client, outbound);
    }
    private void Update()
    {
        float elapsed = Time.unscaledTime - sampleAt;
        if (elapsed < 1f) return;
        serverIn = si / elapsed; serverOut = so / elapsed;
        clientIn = ci / elapsed; clientOut = co / elapsed;
        si = so = ci = co = 0; sampleAt = Time.unscaledTime;
    }
    public static void Flash(string message)
    {
        Debug.Log($"[Client] Flash: {message}");
        if (Time.unscaledTime >= flashUntil) flashes.Clear();
        flashes.Add(message);
        while (flashes.Count > 3) flashes.RemoveAt(0);
        flashUntil = Time.unscaledTime + 3f;
    }
    private void OnGUI()
    {
        if (manager == null) return;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
        }
        float scale = Mathf.Clamp(Screen.width / 1280f, 0.7f, 1.5f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUILayout.BeginArea(new Rect(16, 16, 300, Screen.height / scale - 32), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.Label("PONG / NETWORK LAB", title);
        string serverStatus = manager.IsServerStarted
            ? $"ONLINE ({manager.ServerManager.Clients.Count} client(s))"
            : "OFFLINE";
        GUILayout.Label($"Server: {serverStatus}   Client: {(manager.IsClientStarted ? "ONLINE" : "OFFLINE")}", body);
        GUILayout.Label("Host IP / localhost", body);
        GUI.SetNextControlName("HostAddress");
        GUI.enabled = !manager.IsClientStarted;
        address = GUILayout.TextField(address, 100);
        GUI.enabled = true;
        EditingAddress = GUI.GetNameOfFocusedControl() == "HostAddress"
                      || GUI.GetNameOfFocusedControl() == "JoinCode"
                      || GUI.GetNameOfFocusedControl() == "HostId";
        bool serverUp = manager.IsServerStarted;
        bool clientUp = manager.IsClientStarted;
        bool bothStopped = !serverUp && !clientUp;
        bool hostUp = serverUp && clientUp;
        if (_relayBusy)
        {
            GUILayout.Label("Connecting via Relay...", body);
        }
        else
        {
            GUILayout.BeginHorizontal();
            if (hostUp)
            {
                if (GUILayout.Button("Stop Host", GUILayout.Height(32)))
                {
                    GUI.FocusControl(null);
                    _relayCode = "";
                    _myId = "";
                    manager.ClientManager.StopConnection();
                    manager.ServerManager.StopConnection(true);
                }
            }
            else
            {
                if (GUILayout.Button(serverUp ? "Stop Server" : "Start Server", GUILayout.Height(32)))
                {
                    GUI.FocusControl(null);
                    if (serverUp) { _relayCode = ""; _myId = ""; manager.ServerManager.StopConnection(true); }
                    else manager.ServerManager.StartConnection();
                }
                // One click, one process: the server starts first, then the local client joins it.
                if (bothStopped && GUILayout.Button("Start Host", GUILayout.Height(32)))
                {
                    GUI.FocusControl(null);
                    manager.ServerManager.StartConnection();
                    ushort port = manager.TransportManager.Transport.GetPort();
                    if (port == 0) port = 7770;
                    manager.ClientManager.StartConnection("127.0.0.1", port);
                }
                if (GUILayout.Button(clientUp ? "Stop Client" : "Start Client", GUILayout.Height(32)))
                {
                    GUI.FocusControl(null);
                    if (clientUp) manager.ClientManager.StopConnection();
                    else { manager.TransportManager.Transport.SetClientAddress(address.Trim()); manager.ClientManager.StartConnection(); }
                }
            }
            GUILayout.EndHorizontal();
            if (bothStopped)
            {
                if (GUILayout.Button("Host via Relay", GUILayout.Height(28)))
                {
                    GUI.FocusControl(null);
                    HostViaRelay();
                }
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("JoinCode");
                _joinCode = GUILayout.TextField(_joinCode, 12);
                if (GUILayout.Button("Join via Relay", GUILayout.Height(24)))
                {
                    GUI.FocusControl(null);
                    JoinViaRelay();
                }
                GUILayout.EndHorizontal();
                if (GUILayout.Button("Host P2P", GUILayout.Height(28)))
                {
                    GUI.FocusControl(null);
                    HostP2P();
                }
                GUILayout.BeginHorizontal();
                GUI.SetNextControlName("HostId");
                _hostId = GUILayout.TextField(_hostId, 64);
                if (GUILayout.Button("Join P2P", GUILayout.Height(24)))
                {
                    GUI.FocusControl(null);
                    JoinP2P();
                }
                GUILayout.EndHorizontal();
                _forceRelay = GUILayout.Toggle(_forceRelay, "Force relay");
            }
        }
        if (serverUp && !string.IsNullOrEmpty(_myId))
        {
            GUILayout.Label($"MY ID: {_myId}", body);
            if (GUILayout.Button("Copy", GUILayout.Height(24)))
                GUIUtility.systemCopyBuffer = _myId;
        }
        if (!string.IsNullOrEmpty(_relayCode) && serverUp)
            GUILayout.Label($"JOIN CODE: {_relayCode}", title);
        var local = PaddleController.Local;
        GUILayout.Label(local == null ? "You: not connected" : $"You: client {local.Owner.ClientId} / {PaddleController.SideName(local.Side.Value)}", body);
        GUILayout.Label($"Paddles in All: {PaddleController.All.Count}", body);
        string road = manager.TransportManager.Transport != null ? manager.TransportManager.Transport.GetType().Name : "Transport";
        GUILayout.Label($"RTT {manager.TimeManager.RoundTripTime} ms   Tick {manager.TimeManager.LocalTick}\nRate {manager.TimeManager.TickRate} Hz / {road}", body);
        GUILayout.Label($"Server IN {serverIn:F0} / OUT {serverOut:F0} B/s\nClient IN {clientIn:F0} / OUT {clientOut:F0} B/s", body);
        GUILayout.Space(12);
        foreach (var panel in Panels) GUILayout.Label(panel(), body);
        GUILayout.Space(10);
        GUILayout.Label("MOVE  W/S or arrows\nSERVE  Space (your turn)\nDEBUG  C: spam / X: speed / T: teleport / G: score=9\nTwo players required. Extra clients spectate.", body);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        if (Time.unscaledTime < flashUntil)
            GUI.Box(new Rect(Screen.width / scale / 2 - 240, 24, 480, 80), string.Join("\n", flashes), title);
        GUI.matrix = Matrix4x4.identity;
    }
    private async void HostViaRelay()
    {
        if (_relayBusy) return;
        _relayBusy = true;
        try
        {
            _relayCode = await RelayLink.HostAsync(manager);
        }
        catch (Exception ex)
        {
            _relayCode = "";
            Debug.LogError($"[Relay] Host failed: {ex.Message}");
            Flash("RELAY HOST FAILED");
        }
        finally
        {
            _relayBusy = false;
        }
    }
    private async void JoinViaRelay()
    {
        if (_relayBusy) return;
        _relayBusy = true;
        try
        {
            await RelayLink.JoinAsync(manager, _joinCode);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Relay] Join failed: {ex.Message}");
            Flash("RELAY JOIN FAILED");
        }
        finally
        {
            _relayBusy = false;
        }
    }
    private void OnServerState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            var eos = manager.TransportManager.Transport as FishyEOS;
            if (eos != null) _myId = eos.LocalProductUserId;
            WatchConnections();
            // Re-apply after EOS authentication so the toggle is not lost.
            ApplyRelayControl();
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            UnwatchConnections();
            _myId = "";
        }
    }
    private void OnClientState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            _clientWasStarted = true;
            ApplyRelayControl();
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped && _clientWasStarted)
        {
            _clientWasStarted = false;
            if (manager != null && !manager.ServerManager.Started)
                Flash("HOST LEFT");
        }
    }
    private void WatchConnections()
    {
        var p2p = FishNet.Plugins.FishyEOS.Util.EOS.GetCachedP2PInterface();
        if (p2p == null || _peerNotifyHandle != 0) return;
        var eos = manager.TransportManager.Transport as FishyEOS;
        var options = new AddNotifyPeerConnectionEstablishedOptions
        {
            LocalUserId = FishNet.Plugins.FishyEOS.Util.EOS.LocalProductUserId,
            SocketId = new SocketId { SocketName = eos != null ? eos.SocketName : "FishyEOS" }
        };
        _peerNotifyHandle = p2p.AddNotifyPeerConnectionEstablished(ref options, null, OnPeer);
    }
    private void UnwatchConnections()
    {
        if (_peerNotifyHandle == 0) return;
        FishNet.Plugins.FishyEOS.Util.EOS.GetCachedP2PInterface()?.RemoveNotifyPeerConnectionEstablished(_peerNotifyHandle);
        _peerNotifyHandle = 0;
    }
    private void OnPeer(ref OnPeerConnectionEstablishedInfo info)
    {
        Debug.Log($"[P2P] {info.RemoteUserId}: {info.NetworkType}");
    }
    private void ApplyRelayControl()
    {
        var p2p = FishNet.Plugins.FishyEOS.Util.EOS.GetCachedP2PInterface();
        if (p2p == null) return;
        var options = new SetRelayControlOptions
        {
            RelayControl = _forceRelay ? RelayControl.ForceRelays : RelayControl.AllowRelays
        };
        p2p.SetRelayControl(ref options);
    }
    private void HostP2P()
    {
        ApplyRelayControl();
        manager.ServerManager.StartConnection();
        manager.ClientManager.StartConnection();
    }
    private void JoinP2P()
    {
        string id = (_hostId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(id)) return;
        if (id.Length != 32)
        {
            Flash("ID MUST BE 32 CHARACTERS");
            return;
        }
        var eos = manager.TransportManager.Transport as FishyEOS;
        if (eos == null) return;
        ApplyRelayControl();
        // FishyEOS.SetClientAddress is a no-op; the transport reads RemoteProductUserId.
        eos.RemoteProductUserId = id;
        manager.ClientManager.StartConnection();
    }
    private void OnDestroy()
    {
        UnwatchConnections();
        if (manager != null) manager.ServerManager.OnServerConnectionState -= OnServerState;
        if (manager != null) manager.ClientManager.OnClientConnectionState -= OnClientState;
        if (statistics != null) statistics.OnNetworkTraffic -= Traffic;
        EditingAddress = false;
        flashes.Clear();
    }
}
